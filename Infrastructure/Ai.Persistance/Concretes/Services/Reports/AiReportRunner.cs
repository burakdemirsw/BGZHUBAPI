using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;
using Domain.Exceptions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <inheritdoc />
internal sealed class AiReportRunner(
    IAiChatListReader listReader,
    IMemoryCache cache,
    ILogger<AiReportRunner> logger) : IAiReportRunner
{
    private const string CacheKeyPrefix = "AiReportSource:";
    private const string StatusHeader = "Durum";
    private const int MaxConcurrentRuns = 4;
    private const int MaxCachedRows = 5_000;

    // Kolon adı düzeltilen rapor ve ekranda görülüp Excel'e aktarılan rapor listeyi yeniden okumaz.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    // Uzun liste bellekte kurulur ve sağlayıcıya art arda istek atar; aynı anda sınırlı sayıda rapor okunur.
    private static readonly SemaphoreSlim RunSlots = new(MaxConcurrentRuns);

    private sealed record SourceResult(ReportSourceSheet Sheet, bool IsTruncated);

    /// <inheritdoc />
    public async Task<bool> SupportsPeriodAsync(Guid companyId, AiReportDefinition definition, CancellationToken cancellationToken = default)
    {
        foreach (var source in definition.Sources)
        {
            var tool = await listReader.GetToolAsync(companyId, source.ToolName, cancellationToken);
            if (ReportDateArguments.SupportsPeriod(tool, FirstArguments(source)))
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<AiReportDateRange?> GetFixedRangeAsync(Guid companyId, AiReportDefinition definition, CancellationToken cancellationToken = default)
    {
        foreach (var source in definition.Sources)
        {
            var tool = await listReader.GetToolAsync(companyId, source.ToolName, cancellationToken);
            if (ReportDateArguments.ReadRange(tool, source.Arguments) is { } range)
                return range;
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<AiReportRun> RunAsync(Guid companyId, AiReportDefinition definition, AiReportRunOptions options, CancellationToken cancellationToken = default)
    {
        // Saat dilimi belirtilmez: UTC diye giden saati tarayıcı bir kez daha ileri alır.
        var preparedAt = DateTime.SpecifyKind(DateTime.UtcNow + TurkeyOffset, DateTimeKind.Unspecified);
        var period = options.Period ?? definition.Period;
        var range = period is null ? null : AiReportPeriods.Resolve(period, DateOnly.FromDateTime(preparedAt));

        var results = new List<SourceResult>(definition.Sources.Count);
        await RunSlots.WaitAsync(cancellationToken);
        try
        {
            foreach (var source in definition.Sources)
                results.Add(await ReadAsync(companyId, source, range, options.Refresh, cancellationToken));
        }
        finally
        {
            RunSlots.Release();
        }

        var sheets = results.ConvertAll(result => result.Sheet);
        return new AiReportRun(
            ReportTableBuilder.Build(sheets, definition, options.IsStrict),
            period,
            range ?? await GetFixedRangeAsync(companyId, definition, cancellationToken),
            CountStatuses(sheets),
            [.. sheets.Select(sheet => sheet.Title).Distinct()],
            results.Exists(result => result.IsTruncated),
            preparedAt);
    }

    private async Task<SourceResult> ReadAsync(Guid companyId, AiReportSource source, AiReportDateRange? range, bool refresh, CancellationToken cancellationToken)
    {
        // Araç izni önbellekteki sonuçta da denetlenir.
        var tool = await listReader.GetToolAsync(companyId, source.ToolName, cancellationToken);
        var arguments = range is null ? source.Arguments : ReportDateArguments.Apply(tool, FirstArguments(source), range);

        var cacheKey = BuildCacheKey(companyId, tool.Name, arguments);
        if (!refresh && cache.TryGetValue(cacheKey, out SourceResult? cached) && cached is not null)
            return cached;

        var list = await listReader.ReadAsync(companyId, tool.Name, arguments, cancellationToken);
        if (!list.Success)
        {
            logger.LogWarning("Rapor için liste okunamadı. Tool={ToolName}, Error={Error}", tool.Name, list.ErrorMessage);
            throw AppErrors.AiChatExportFailed;
        }

        var headers = ExportLayout.Find(list.Kind)?.Columns.Select(column => column.Header).ToList() ?? [];
        var result = new SourceResult(new ReportSourceSheet(list.Title, ExportSheetBuilder.Build(list), headers), list.IsTruncated);
        if (result.Sheet.Sheet.Rows.Count <= MaxCachedRows)
            cache.Set(cacheKey, result, CacheDuration);

        return result;
    }

    private static Dictionary<string, int> CountStatuses(IReadOnlyList<ReportSourceSheet> sheets)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var sheet in sheets.Select(source => source.Sheet))
        {
            var index = sheet.Columns.ToList().FindIndex(column => column.Header == StatusHeader);
            if (index < 0)
                continue;

            foreach (var status in sheet.Rows.Select(row => row[index]).OfType<string>())
                counts[status] = counts.GetValueOrDefault(status) + 1;
        }

        return counts;
    }

    private static string FirstArguments(AiReportSource source) => source.Arguments.FirstOrDefault() ?? "{}";

    private static string BuildCacheKey(Guid companyId, string toolName, IReadOnlyList<string> arguments)
        => $"{CacheKeyPrefix}{companyId}:{toolName}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(arguments))))}";
}
