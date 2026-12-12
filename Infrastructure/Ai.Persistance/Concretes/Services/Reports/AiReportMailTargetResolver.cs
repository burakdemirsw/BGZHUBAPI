using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.AiChatServices;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Sohbetten gönderilecek rapor: kayıtlı rapor ya da sohbette hazırlanmış, henüz kaydedilmemiş olan.</summary>
/// <param name="Saved">Kayıtlı rapor; gönderilirken kaydedilecekse null.</param>
/// <param name="Definition">Gönderimde kullanılacak dönemle tarif.</param>
internal sealed record AiReportMailTarget(string Name, AiReport? Saved, AiReportDefinition Definition, bool SupportsPeriod, string? FixedRange)
{
    internal string? PeriodLabel => AiReportPeriods.LabelOf(Definition.Period) ?? FixedRange;

    /// <summary>Raporu onay özetine bağlayan değer: kayıtlı raporda kaydı, diğerinde tarifi.</summary>
    internal string Key => Saved is null ? JsonSerializer.Serialize(Definition) : SavedKey(Saved.Id);

    /// <summary>Rapor kaydedildikten sonraki değer; kaydetmeden önce onaylanan iş aynı cevapta ikinci kez yapılmasın.</summary>
    internal string SavedKey(Guid reportId) => $"{reportId}|{Definition.Period}";
}

/// <summary>Hangi raporun gönderileceğini bulur: adı söylenen kayıtlı rapor, yoksa sohbetteki son rapor ya da liste.</summary>
internal sealed class AiReportMailTargetResolver(AiReportAccess access, AiReportMessageReader messageReader)
{
    private const int MaxSuggestions = 10;

    /// <param name="title">Kaydedilmemiş listeye verilecek ad.</param>
    /// <param name="isScheduled">Zamanlama: kayıtlı raporu yalnız yazan zamanlar ve rapor kendi dönemiyle gider.</param>
    /// <exception cref="AppException">Rapor bulunamadı; mesaj modelin ne yapacağını söyler.</exception>
    internal async Task<AiReportMailTarget> ResolveAsync(
        AiReportMailChatContext context, Guid userId, string? reportName, string? title, string? period, bool isScheduled, CancellationToken cancellationToken)
    {
        // Kayıtlı raporlar kullanıcının şirketine aittir; başka şirketin sohbetinden gönderilmez.
        if (await access.GetCompanyIdAsync(userId, cancellationToken) != context.CompanyId)
            throw AppErrors.AiReportInvalidRequest("Bu sohbet kullanıcının şirketine ait değil; rapor gönderilemez.");

        if (!string.IsNullOrWhiteSpace(reportName))
            return BuildSaved(await FindByNameAsync(context, userId, reportName, cancellationToken), userId, period, shownPeriod: null, isScheduled);

        var report = await FindInChatAsync(context, cancellationToken)
            ?? throw AppErrors.AiReportInvalidRequest("Bu sohbette gönderilecek rapor ya da liste yok. Önce raporu hazırla ya da kayıtlı raporun adını reportName ile ver.");

        var definition = report.Definition with { Period = AiReportPeriodGuard.ValidateOverride(period, report.SupportsPeriod) ?? report.Definition.Period };
        if (await FindSavedAsync(context, userId, report.SavedReportId, definition, cancellationToken) is { } saved)
            return BuildSaved(saved, userId, period, report.Definition.Period, isScheduled);

        var name = AiReportText.ToSingleLine(string.IsNullOrWhiteSpace(title) ? report.Name : title);
        if (name.Length == 0)
            throw AppErrors.AiReportInvalidRequest("Bu liste kaydedilerek gönderilir; title ile kısa Türkçe bir ad ver (ör. Dünkü siparişler).");

        return new AiReportMailTarget(name, Saved: null, definition, report.SupportsPeriod, report.FixedRange?.ToString());
    }

    private async Task<AiReport> FindByNameAsync(AiReportMailChatContext context, Guid userId, string reportName, CancellationToken cancellationToken)
    {
        var reports = await (await access.GetVisibleAsync(userId, cancellationToken))
            .Where(report => report.CompanyId == context.CompanyId)
            .ToListAsync(cancellationToken);

        var named = AiSavedReportMatcher.SelectNamed(reports, userId);
        var matches = AiSavedReportMatcher.Find(named, reportName);
        if (matches.Count == 1)
            return matches[0];

        var names = string.Join(", ", (matches.Count > 0 ? matches : named).Take(MaxSuggestions).Select(report => report.Name));
        throw AppErrors.AiReportInvalidRequest(matches.Count > 0
            ? $"Bu ada birden çok rapor uyuyor: {names}. Kullanıcıya hangisini istediğini sor."
            : $"Bu adla kayıtlı rapor yok.{(names.Length > 0 ? $" Kayıtlı raporlar: {names}." : string.Empty)} Sohbetteki son raporu göndermek için reportName'i boş bırak.");
    }

    /// <summary>Bu turda hazırlanan rapor yanıttan önce kayıtlarda yoktur; araçların sonucundan okunur.</summary>
    private async Task<AiMessageReport?> FindInChatAsync(AiReportMailChatContext context, CancellationToken cancellationToken)
    {
        var current = AiChatRenderPayloadBuilder.Build(finalResponse: null, [.. context.PreviousExecutions]).Payload;
        return await messageReader.ReadAsync(context.CompanyId, current, DateTime.UtcNow, cancellationToken)
            ?? await messageReader.FindLatestAsync(context.CompanyId, context.ConversationId, cancellationToken);
    }

    /// <summary>
    /// Yanıtta açılan kayıtlı rapor ya da kullanıcının zaten kaydettiği aynı rapor; aynı istek her tekrarlandığında yeni kayıt
    /// oluşmasın. Bu sohbetten kaydedilen raporda dönem farkına bakılmaz (kaydederken değiştirilebilir).
    /// </summary>
    private async Task<AiReport?> FindSavedAsync(
        AiReportMailChatContext context, Guid userId, Guid? openedReportId, AiReportDefinition definition, CancellationToken cancellationToken)
    {
        var reports = await access.GetVisibleAsync(userId, cancellationToken);
        if (openedReportId is not null)
            return await reports.FirstOrDefaultAsync(item => item.Id == openedReportId, cancellationToken);

        var own = await reports
            .Where(item => item.CreatedUserId == userId && item.CompanyId == context.CompanyId)
            .ToListAsync(cancellationToken);

        return own
            .OrderByDescending(item => item.ConversationId == context.ConversationId)
            .ThenByDescending(item => item.UpdatedDate)
            .FirstOrDefault(item => IsSame(AiReportAccess.ReadDefinition(item), definition, ignorePeriod: item.ConversationId == context.ConversationId));
    }

    private static bool IsSame(AiReportDefinition first, AiReportDefinition second, bool ignorePeriod)
        => (ignorePeriod || first.Period == second.Period) && WithoutPeriod(first) == WithoutPeriod(second);

    private static string WithoutPeriod(AiReportDefinition definition) => JsonSerializer.Serialize(definition with { Period = null });

    private static AiReportMailTarget BuildSaved(AiReport report, Guid userId, string? requestedPeriod, string? shownPeriod, bool isScheduled)
    {
        var definition = AiReportAccess.ReadDefinition(report);
        var requested = AiReportPeriodGuard.ValidateOverride(requestedPeriod, report.SupportsPeriod);
        if (isScheduled && report.CreatedUserId != userId)
            throw AppErrors.AiReportInvalidRequest($"Bu raporu {AiReportMapper.FullName(report.CreatedUser)} yazdı, yalnız o zamanlayabilir. Kullanıcı isterse rapor şimdi gönderilebilir.");
        if (isScheduled && requested is not null && requested != definition.Period)
            throw AppErrors.AiReportInvalidRequest($"Kayıtlı rapor kendi dönemiyle ({AiReportPeriods.LabelOf(definition.Period) ?? report.FixedRange}) zamanlanır. "
                + "Dönemi raporun sayfasından değiştirilebilir ya da istenen dönemle yeni rapor hazırlanıp o zamanlanabilir; kullanıcıya sor.");

        var period = isScheduled ? definition.Period : requested ?? shownPeriod ?? definition.Period;
        return new AiReportMailTarget(report.Name, report, definition with { Period = period }, report.SupportsPeriod, report.FixedRange);
    }
}
