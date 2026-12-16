using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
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

/// <summary>Kısayolun sohbetteki cevabı.</summary>
/// <param name="Execution">Ekrana çizilecek rapor; kısayol bulunamadıysa ya da çalışmadıysa null.</param>
/// <param name="StepResult">Cevabın adımında yazan kısa sonuç (ör. 3 satır).</param>
internal sealed record AiReportShortcutAnswer(string Text, NebimToolExecutionResponse? Execution, string StepResult);

/// <summary>
/// AI Sohbet'te "/ad" yazılınca kayıtlı raporu AI çalışmadan çalıştırır: kaynaklar şirketin izinleriyle yeniden okunur,
/// tablo sunucuda hesaplanır, kredi düşmez. Kısayolu AI bir kez yazar (<c>create_report</c> → <c>shortcut</c>).
/// </summary>
internal interface IAiReportShortcutService
{
    /// <param name="companyId">Konuşmanın şirketi; başka şirketin kısayolu çalışmaz.</param>
    Task<AiReportShortcutAnswer> AnswerAsync(Guid companyId, Guid userId, string command, CancellationToken cancellationToken = default);
}

internal static class AiReportShortcuts
{
    /// <summary>Her kısayol adı bir kez: kullanıcının kendi raporu, yoksa şirketinde paylaşılanların en son düzenleneni.</summary>
    internal static IEnumerable<AiReport> SelectByCommand(IEnumerable<AiReport> reports, Guid userId)
        => reports
            .Where(report => report.Command is not null)
            .GroupBy(report => report.Command!, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(report => report.CreatedUserId == userId).ThenByDescending(report => report.UpdatedDate).First());
}

/// <inheritdoc />
internal sealed class AiReportShortcutService(
    AiReportAccess access,
    IAiReportRepository reportRepository,
    IAiReportRunner reportRunner,
    ILogger<AiReportShortcutService> logger) : IAiReportShortcutService
{
    internal const string ToolName = "run_shortcut";

    private const int MaxListedShortcuts = 10;
    private const string CountPlaceholder = "{adet}";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <inheritdoc />
    public async Task<AiReportShortcutAnswer> AnswerAsync(Guid companyId, Guid userId, string command, CancellationToken cancellationToken = default)
    {
        var reports = await (await access.GetVisibleAsync(userId, cancellationToken))
            .Where(report => report.CompanyId == companyId && report.Command != null)
            .ToListAsync(cancellationToken);
        var shortcuts = AiReportShortcuts.SelectByCommand(reports, userId).ToList();

        var report = shortcuts.Find(item => item.Command == command);
        if (report is null)
            return NotFound(command, shortcuts);

        AiReportRun run;
        try
        {
            run = await reportRunner.RunSavedAsync(report, new AiReportRunOptions(), cancellationToken);
        }
        catch (AppException ex)
        {
            return new AiReportShortcutAnswer($"/{command} çalıştırılamadı: {ex.Message}", null, "Çalıştırılamadı");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Kısayol çalıştırılamadı. CompanyId={CompanyId}, ReportId={ReportId}", companyId, report.Id);
            return new AiReportShortcutAnswer($"/{command} şu an çalıştırılamadı. Biraz sonra yeniden deneyin.", null, "Çalıştırılamadı");
        }

        var rowCount = run.Table.Sheet.Rows.Count;
        await reportRepository.RecordRunAsync(report.Id, rowCount, cancellationToken);

        // Excel ve yeniden kaydetme ekrandaki dönemi kullanır.
        var definition = AiReportAccess.ReadDefinition(report) with { Period = run.Period };
        var execution = AiReportChatResponse.Success(ToolName, new AiChatReport(report.Name, definition, report.Id), run);
        return new AiReportShortcutAnswer(BuildText(report, definition, run, command, userId), execution, $"{FormatCount(rowCount)} satır");
    }

    private static string BuildText(AiReport report, AiReportDefinition definition, AiReportRun run, string command, Guid userId)
    {
        var rowCount = run.Table.Sheet.Rows.Count;
        var result = rowCount == 0
            ? definition.EmptyMessage ?? "Kayıt bulunamadı."
            : definition.ResultMessage?.Replace(CountPlaceholder, FormatCount(rowCount), StringComparison.OrdinalIgnoreCase)
                ?? $"{FormatCount(rowCount)} kayıt bulundu.";

        var text = new StringBuilder($"**{report.Name}**");
        if (run.PeriodText is { } period)
            text.Append($" · {period}");

        text.Append("\n\n").Append(result);
        if (run.IsTruncated)
            text.Append(" Liste çok uzun olduğu için okunabilen kısım hesaplandı; sonuç eksik olabilir.");

        var owner = report.CreatedUserId == userId ? string.Empty : $" ({AiReportMapper.FullName(report.CreatedUser)} paylaştı)";
        text.Append($"\n\n/{command} kısayoluyla AI kullanılmadan hazırlandı{owner}; kredi düşmedi.");
        return text.ToString();
    }

    private static AiReportShortcutAnswer NotFound(string command, List<AiReport> shortcuts)
    {
        var text = new StringBuilder($"/{command} adında kayıtlı kısayol yok.");
        if (shortcuts.Count > 0)
        {
            var names = shortcuts.Select(item => $"/{item.Command}").Order(StringComparer.Ordinal).Take(MaxListedShortcuts);
            text.Append($" Kısayollar: {string.Join(", ", names)}.");
        }

        text.Append(" Bir cevabı kısayol yapmak için cevabın ardından \"bunu /ad olarak kaydet\" yazın.");
        return new AiReportShortcutAnswer(text.ToString(), null, "Kısayol bulunamadı");
    }

    private static string FormatCount(int count) => count.ToString("N0", Turkish);
}
