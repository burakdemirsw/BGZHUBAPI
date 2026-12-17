using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap raporu: soru tarihine göre aralıktaki soruların cevaplanma süresi, cevabın kaynağı (otomatik, AI
/// destekli, elle, pazaryeri paneli; cevap kaydındaki <c>Source</c>), kaynak / kullanıcı / pazaryeri kırılımları, AI
/// konuları, otomatik cevaplamanın bekletme nedenleri, günlük seyir, en çok soru alan ürünler ve ret nedenleri. Sorular
/// satır başına küçük bir izdüşümle bir kez okunur, gruplama bellekte yapılır (medyan ve gün doldurma SQL'de zahmetli).
/// </summary>
public sealed class MarketplaceQuestionReportService(
    IMarketplaceQuestionRepository questionRepository,
    IMarketplaceQuestionAiDraftRepository aiDraftRepository,
    IMarketplaceQuestionAiAttemptRepository aiAttemptRepository,
    IUserRepository userRepository,
    ICompanyAccessService companyAccess) : IMarketplaceQuestionReportService
{
    private const int DefaultRangeDays = 30;
    private const int MaxRangeDays = 366;
    private const int ProductLimit = 20;
    private const int RejectReasonLimit = 10;
    private const int UserLimit = 50;
    private const string ExpiredStatusCode = "CLOSED";

    /// <summary>Türkiye'de yaz saati uygulanmıyor; gün sınırı sabit UTC+3 ile hesaplanır.</summary>
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <inheritdoc />
    public async Task<MarketplaceQuestionReportResponse> GetReportAsync(MarketplaceQuestionReportRequest request, Guid userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await ResolveCompanyIdAsync(userId, request.CompanyId, cancellationToken);

        var utcNow = DateTime.UtcNow;
        var end = request.EndDate ?? utcNow;
        var start = request.StartDate ?? end.AddDays(-DefaultRangeDays);
        if (start > end)
            throw AppErrors.MarketplaceQuestionInvalidRequest("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
        if ((end - start).TotalDays > MaxRangeDays)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Rapor aralığı en fazla {MaxRangeDays} gün olabilir.");

        var query = questionRepository.GetWhere(
            q => q.CompanyId == companyId && q.QuestionDate >= start && q.QuestionDate <= end, tracking: false);
        if (!string.IsNullOrWhiteSpace(request.ProviderCode))
        {
            var providerCode = request.ProviderCode.Trim();
            query = query.Where(q => q.CompanyExtension.Extension.Code == providerCode);
        }

        var drafts = aiDraftRepository.GetWhere(d => d.CompanyId == companyId, tracking: false);
        var rows = await query
            .Select(q => new
            {
                q.CompanyExtensionId,
                ProviderCode = q.CompanyExtension.Extension.Code,
                ProviderName = q.CompanyExtension.Extension.Name,
                ProviderPhotoUrl = q.CompanyExtension.Extension.PhotoUrl,
                q.QuestionDate,
                q.StatusCode,
                IsOpen = q.Status != null && q.Status.IsOpen,
                q.ProductCode,
                q.ProductName,
                q.ImageUrl,
                q.ProductUrl,
                // Sorunun kaynağı ilk reddedilmemiş cevabınınkidir (cevap süresi de ondan ölçülür).
                FirstAnswer = q.Answers
                    .Where(a => !a.IsRejected)
                    .OrderBy(a => a.AnswerDate ?? a.CreatedDate)
                    .Select(a => new { Date = a.AnswerDate ?? a.CreatedDate, a.Source, a.IsAiDraftUnchanged, a.AnsweredByUserId })
                    .FirstOrDefault(),
                Category = drafts.Where(d => d.QuestionId == q.Id).Select(d => d.Category).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var urgentCount = await query.WhereUrgent(utcNow).CountAsync(cancellationToken);

        var rejectReasons = await query
            .SelectMany(q => q.Answers.Where(a => a.IsRejected))
            .GroupBy(a => a.RejectReason ?? "")
            .Select(g => new { Reason = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var rejectedByUser = await query
            .SelectMany(q => q.Answers.Where(a => a.IsRejected && a.AnsweredByUserId != null))
            .GroupBy(a => a.AnsweredByUserId!.Value)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.UserId, g => g.Count, cancellationToken);

        // Otomatik cevaplamanın göndermediği denemeler (bekletilen ya da hata alan); kullanıcı sonra gönderse de neden kalır.
        var holdReasons = await aiAttemptRepository
            .GetWhere(a => a.CompanyId == companyId
                && a.RequestSource == AiRequestSources.MarketplaceQuestionAutoAnswer
                && a.OutcomeReason != null, tracking: false)
            .Where(a => query.Any(q => q.Id == a.QuestionId))
            .GroupBy(a => a.OutcomeReason!)
            .Select(g => new MarketplaceQuestionReportHoldReason(g.Key, g.Count()))
            .ToListAsync(cancellationToken);

        var answered = rows
            .Where(r => r.FirstAnswer is not null)
            .Select(r => new
            {
                Row = r,
                r.FirstAnswer!.Source,
                r.FirstAnswer.IsAiDraftUnchanged,
                r.FirstAnswer.AnsweredByUserId,
                Minutes = Math.Max(0, (r.FirstAnswer.Date - r.QuestionDate).TotalMinutes)
            })
            .ToList();
        var responseMinutes = answered.Select(a => a.Minutes).ToList();

        static bool IsApp(string source) =>
            source is MarketplaceQuestionAnswerSources.Manual or MarketplaceQuestionAnswerSources.AiAssisted;

        var aiAssisted = answered.Where(a => a.Source == MarketplaceQuestionAnswerSources.AiAssisted).ToList();
        var answerSources = new MarketplaceQuestionReportAnswerSources(
            answered.Count(a => a.Source == MarketplaceQuestionAnswerSources.AiAuto),
            aiAssisted.Count,
            aiAssisted.Count(a => a.IsAiDraftUnchanged),
            answered.Count(a => a.Source == MarketplaceQuestionAnswerSources.Manual),
            answered.Count(a => a.Source == MarketplaceQuestionAnswerSources.Marketplace));

        var sourceTimes = MarketplaceQuestionAnswerSources.All
            .Select(source =>
            {
                var minutes = answered.Where(a => a.Source == source).Select(a => a.Minutes).ToList();
                return new MarketplaceQuestionReportSourceTime(
                    source, minutes.Count, minutes.Count > 0 ? minutes.Average() : null, Median(minutes));
            })
            .ToList();

        var answeredByUser = answered
            .Where(a => a.AnsweredByUserId is not null)
            .GroupBy(a => a.AnsweredByUserId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var userIds = answeredByUser.Keys.Union(rejectedByUser.Keys).ToList();
        var userNames = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await userRepository
                .GetWhere(u => userIds.Contains(u.Id), tracking: false)
                .ToDictionaryAsync(u => u.Id, u => $"{u.Name} {u.LastName}".Trim(), cancellationToken);
        var users = userIds
            .Select(id =>
            {
                var items = answeredByUser.GetValueOrDefault(id) ?? [];
                var assisted = items.Where(a => a.Source == MarketplaceQuestionAnswerSources.AiAssisted).ToList();
                return new MarketplaceQuestionReportUser(
                    userNames.GetValueOrDefault(id) ?? "Silinmiş kullanıcı",
                    items.Count,
                    assisted.Count,
                    assisted.Count(a => a.IsAiDraftUnchanged),
                    rejectedByUser.GetValueOrDefault(id),
                    Median(items.Select(a => a.Minutes).ToList()));
            })
            .OrderByDescending(u => u.AnswerCount)
            .ThenBy(u => u.UserName)
            .Take(UserLimit)
            .ToList();

        var platforms = rows
            .GroupBy(r => r.CompanyExtensionId)
            .Select(g =>
            {
                var first = g.First();
                var platformAnswered = answered.Where(a => a.Row.CompanyExtensionId == g.Key).ToList();
                return new MarketplaceQuestionReportPlatform(
                    first.ProviderCode, first.ProviderName, first.ProviderPhotoUrl,
                    g.Count(), platformAnswered.Count, g.Count(r => r.IsOpen),
                    platformAnswered.Count > 0 ? platformAnswered.Average(a => a.Minutes) : null,
                    platformAnswered.Count(a => IsApp(a.Source)),
                    platformAnswered.Count(a => a.Source == MarketplaceQuestionAnswerSources.AiAuto),
                    platformAnswered.Count(a => a.Source == MarketplaceQuestionAnswerSources.Marketplace));
            })
            .OrderByDescending(p => p.TotalCount)
            .ToList();

        var categories = rows
            .Where(r => !string.IsNullOrEmpty(r.Category))
            .GroupBy(r => r.Category!)
            .Select(g =>
            {
                var assisted = answered
                    .Where(a => a.Row.Category == g.Key && a.Source == MarketplaceQuestionAnswerSources.AiAssisted)
                    .ToList();
                return new MarketplaceQuestionReportCategory(g.Key, g.Count(), assisted.Count, assisted.Count(a => !a.IsAiDraftUnchanged));
            })
            .OrderByDescending(c => c.Count)
            .ToList();

        var products = rows
            .Where(r => !string.IsNullOrWhiteSpace(r.ProductCode))
            .GroupBy(r => new { r.CompanyExtensionId, r.ProductCode })
            .Select(g =>
            {
                var latest = g.MaxBy(r => r.QuestionDate)!;
                var topCategory = g
                    .Where(r => !string.IsNullOrEmpty(r.Category))
                    .GroupBy(r => r.Category)
                    .OrderByDescending(c => c.Count())
                    .Select(c => c.Key)
                    .FirstOrDefault();
                return new MarketplaceQuestionReportProduct(
                    latest.ProviderCode, latest.ProviderName, g.Key.ProductCode!,
                    g.Select(r => r.ProductName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                    g.Select(r => r.ImageUrl).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u)),
                    g.Select(r => r.ProductUrl).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u)),
                    g.Count(), g.Count(r => r.IsOpen), latest.QuestionDate, topCategory);
            })
            .OrderByDescending(p => p.QuestionCount)
            .ThenByDescending(p => p.LastQuestionDate)
            .Take(ProductLimit)
            .ToList();

        return new MarketplaceQuestionReportResponse(
            start,
            end,
            rows.Count,
            answered.Count,
            rows.Count(r => r.IsOpen),
            rows.Count(r => !r.IsOpen && r.StatusCode == ExpiredStatusCode && r.FirstAnswer is null),
            urgentCount,
            responseMinutes.Count > 0 ? responseMinutes.Average() : null,
            Median(responseMinutes),
            responseMinutes.Count(m => m <= MarketplaceQuestionUrgency.Window.TotalMinutes),
            rejectReasons.Sum(r => r.Count),
            answerSources,
            platforms,
            categories,
            rows.Count(r => string.IsNullOrEmpty(r.Category)),
            BuildDays(start, end, rows.Select(r => (r.QuestionDate, r.FirstAnswer?.Source))),
            products,
            rejectReasons
                .OrderByDescending(r => r.Count)
                .Take(RejectReasonLimit)
                .Select(r => new MarketplaceQuestionReportRejectReason(r.Reason, r.Count))
                .ToList(),
            sourceTimes,
            users,
            holdReasons.OrderByDescending(r => r.Count).ToList());
    }

    /// <summary>
    /// Aralıktaki her gün (Türkiye saatiyle) için soru, cevaplanan soru ve cevabın kaynağına göre sayılar; sorusuz gün 0
    /// ile gelir. Cevap kaynağı boşsa soru cevaplanmamıştır.
    /// </summary>
    private static List<MarketplaceQuestionReportDay> BuildDays(DateTime start, DateTime end, IEnumerable<(DateTime QuestionDate, string? Source)> rows)
    {
        var byDay = rows
            .GroupBy(r => (r.QuestionDate + TurkeyOffset).Date)
            .ToDictionary(g => g.Key, g => g.ToList());

        var days = new List<MarketplaceQuestionReportDay>();
        for (var day = (start + TurkeyOffset).Date; day <= (end + TurkeyOffset).Date; day = day.AddDays(1))
        {
            var items = byDay.GetValueOrDefault(day) ?? [];
            days.Add(new MarketplaceQuestionReportDay(
                day,
                items.Count,
                items.Count(r => r.Source is not null),
                items.Count(r => r.Source is MarketplaceQuestionAnswerSources.Manual or MarketplaceQuestionAnswerSources.AiAssisted),
                items.Count(r => r.Source == MarketplaceQuestionAnswerSources.AiAuto),
                items.Count(r => r.Source == MarketplaceQuestionAnswerSources.Marketplace)));
        }
        return days;
    }

    private static double? Median(List<double> values)
    {
        if (values.Count == 0)
            return null;
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    private async Task<Guid> ResolveCompanyIdAsync(Guid userId, Guid? requestedCompanyId, CancellationToken cancellationToken)
    {
        if (requestedCompanyId is { } requested)
        {
            await companyAccess.EnsureCanAccessCompanyAsync(userId, requested, cancellationToken);
            return requested;
        }

        var companyId = await userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        return companyId ?? throw AppErrors.MarketplaceQuestionAccessDenied;
    }
}
