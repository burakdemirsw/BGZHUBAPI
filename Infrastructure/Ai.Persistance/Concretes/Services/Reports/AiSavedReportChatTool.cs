using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <inheritdoc />
internal sealed class AiSavedReportChatTool(
    AiReportAccess access,
    IAiReportRepository reportRepository,
    IAiReportRunner reportRunner,
    ILogger<AiSavedReportChatTool> logger) : IAiSavedReportChatTool
{
    internal const string ToolName = "open_saved_report";

    private const int MaxListedReports = 50;
    private const int MaxSuggestions = 10;
    private const int MaxDescriptionLength = 120;

    private const string Description =
        "Kullanıcının kayıtlı özel raporunu adıyla açar: kaynakları yeniden okur, güncel sonucu tablo olarak ekranda gösterir. "
        + "Kullanıcı aşağıdaki raporlardan birini isterse (adı birebir yazmasa da) yeni sorgu ya da rapor hazırlamadan bu aracı kullan. "
        + "Hangi raporların kayıtlı olduğunu sorarsa bu listeden söyle, aracı çağırma. Listede olmayan bir raporu başka bir raporla karşılama. ";

    private const string EmptyHint = "Bu dönemde raporda kayıt yok. Kullanıcıya söyle, farklı dönem öner.";

    private static readonly JsonSerializerOptions ArgumentJsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record Request(string? Name, string? Period);

    /// <inheritdoc />
    public bool IsSavedReportTool(string toolName) => ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public async Task<OpenAiTool?> GetToolAsync(Guid companyId, Guid? userId, CancellationToken cancellationToken = default)
    {
        if (userId is not { } ownerId)
            return null;

        try
        {
            var reports = await GetReportsAsync(companyId, ownerId, cancellationToken);
            return reports.Count == 0 ? null : BuildTool(reports);
        }
        catch (AppException)
        {
            // Şirketi olmayan kullanıcının raporu da yoktur.
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Rapor listesi okunamazsa sohbet raporsuz sürer.
            logger.LogError(ex, "Kayıtlı raporlar sohbete sunulamadı. CompanyId={CompanyId}, UserId={UserId}", companyId, ownerId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<NebimToolExecutionResponse> ExecuteAsync(Guid companyId, Guid? userId, string argumentsJson, CancellationToken cancellationToken = default)
    {
        if (userId is not { } ownerId)
            return AiReportChatResponse.Failure(ToolName, "Raporu isteyen kullanıcı bilinmiyor.");

        try
        {
            var request = JsonSerializer.Deserialize<Request>(argumentsJson, ArgumentJsonOptions);
            var reports = await GetReportsAsync(companyId, ownerId, cancellationToken);
            var matches = AiSavedReportMatcher.Find(reports, request?.Name ?? string.Empty);

            return matches.Count == 1
                ? await RunAsync(matches[0], ownerId, request?.Period, cancellationToken)
                : BuildChoices(matches.Count == 0 ? reports : matches, isFound: matches.Count > 0);
        }
        catch (JsonException)
        {
            return AiReportChatResponse.Failure(ToolName, "İstek okunamadı; name alanına raporun adını metin olarak yaz.");
        }
        catch (AppException ex)
        {
            return AiReportChatResponse.Failure(ToolName, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Beklenmeyen hata sohbet turunu düşürmez; ayrıntı modele verilmez.
            logger.LogError(ex, "Kayıtlı rapor sohbetten açılamadı. CompanyId={CompanyId}, UserId={UserId}", companyId, ownerId);
            return AiReportChatResponse.Failure(ToolName, "Rapor şu an açılamadı.");
        }
    }

    private async Task<NebimToolExecutionResponse> RunAsync(AiReport report, Guid userId, string? requestedPeriod, CancellationToken cancellationToken)
    {
        var period = AiReportPeriodGuard.ValidateOverride(requestedPeriod, report.SupportsPeriod);
        var run = await reportRunner.RunSavedAsync(report, new AiReportRunOptions(period), cancellationToken);
        await reportRepository.RecordRunAsync(report.Id, run.Table.Sheet.Rows.Count, cancellationToken);

        if (run.Table.Sheet.Rows.Count == 0)
            return AiReportChatResponse.Empty(ToolName, run, EmptyHint);

        // Excel ve yeniden kaydetme ekrandaki dönemi kullanır.
        var definition = AiReportAccess.ReadDefinition(report) with { Period = run.Period };
        return AiReportChatResponse.Success(ToolName, new AiChatReport(report.Name, definition, report.Id), run, BuildNote(report, userId, requestedPeriod));
    }

    /// <summary>
    /// Konuşmanın şirketindeki raporlar, son düzenlenen önce; başka şirketin sohbetine kullanıcının kendi şirketinin raporu
    /// girmez.
    /// </summary>
    private async Task<List<AiReport>> GetReportsAsync(Guid companyId, Guid userId, CancellationToken cancellationToken)
    {
        var reports = await (await access.GetVisibleAsync(userId, cancellationToken))
            .Where(report => report.CompanyId == companyId)
            .ToListAsync(cancellationToken);

        return [.. AiSavedReportMatcher.SelectNamed(reports, userId).OrderByDescending(report => report.UpdatedDate)];
    }

    private static string? BuildNote(AiReport report, Guid userId, string? requestedPeriod)
    {
        var notes = new List<string>();
        if (!report.SupportsPeriod && !string.IsNullOrWhiteSpace(requestedPeriod))
            notes.Add("Bu rapor tarihle okunmaz; istenen dönem uygulanmadı. Kullanıcıya söyle.");
        if (report.CreatedUserId != userId)
            notes.Add($"Raporu {AiReportMapper.FullName(report.CreatedUser)} hazırlayıp şirketle paylaştı.");

        return notes.Count == 0 ? null : string.Join(' ', notes);
    }

    private static NebimToolExecutionResponse BuildChoices(IReadOnlyList<AiReport> reports, bool isFound)
        => AiReportChatResponse.HiddenResult(ToolName, new
        {
            success = false,
            reports = reports.Take(MaxSuggestions).Select(report => report.Name),
            hint = isFound
                ? "Bu ada birden çok rapor uyuyor. Kullanıcıya hangisini istediğini sor."
                : "Bu adla kayıtlı rapor yok. Kullanıcıya söyle; benzeri listedeyse adını öner, yoksa raporu hazırlamayı teklif et."
        });

    private static OpenAiTool BuildTool(List<AiReport> reports)
    {
        // Liste ada göre sıralıdır: rapor değişmedikçe metin aynı kalır, modelin önbelleği bozulmaz.
        var lines = reports
            .Take(MaxListedReports)
            .OrderBy(report => report.Name, StringComparer.Ordinal)
            .ThenBy(report => report.Id)
            .Select(BuildLine);
        var more = reports.Count > MaxListedReports ? "\nListede en son düzenlenenler var; kullanıcı başka bir ad söylerse o adla da çağır." : string.Empty;

        return new OpenAiTool
        {
            Name = ToolName,
            Description = $"{Description}Kayıtlı raporlar:\n{string.Join('\n', lines)}{more}",
            Parameters = new OpenAiFunctionParameters
            {
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["name"] = new() { Type = "string", Description = "Raporun listedeki adı, aynen." },
                    ["period"] = new()
                    {
                        Type = "string",
                        Description = "Yalnız kullanıcı raporun kayıtlı döneminden başka bir dönem isterse. Bunların dışında bir tarih istenirse "
                            + "kayıtlı raporun yalnız bu dönemlerle açılabildiğini söyle.",
                        Enum = [.. AiReportPeriods.Codes]
                    }
                },
                Required = ["name"]
            }
        };
    }

    private static string BuildLine(AiReport report)
    {
        var period = AiReportPeriods.LabelOf(AiReportAccess.ReadDefinition(report).Period) ?? report.FixedRange;
        var description = AiReportText.ToSingleLine(report.Description);
        if (description.Length > MaxDescriptionLength)
            description = $"{description[..MaxDescriptionLength]}…";

        return $"- {report.Name}{(period is null ? string.Empty : $" ({period})")}{(description.Length == 0 ? string.Empty : $": {description}")}";
    }
}
