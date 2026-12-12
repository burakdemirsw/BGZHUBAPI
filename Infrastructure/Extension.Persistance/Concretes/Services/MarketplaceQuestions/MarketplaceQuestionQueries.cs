using System;
using System.Linq;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Domain.Entities;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>Soru listesi ve raporun ortak sorgu parçaları (aynı soru iki ekranda farklı sayılmasın).</summary>
internal static class MarketplaceQuestionQueries
{
    /// <summary>Cevap bekleyen sorular; durumu eşlenemeyen soru açık sayılmaz.</summary>
    public static IQueryable<MarketplaceQuestion> WhereOpen(this IQueryable<MarketplaceQuestion> query) =>
        query.Where(q => q.Status != null && q.Status.IsOpen);

    /// <summary>
    /// Acil sorular (<see cref="MarketplaceQuestionUrgency"/>): son tarihi önümüzdeki 24 saatte dolan ya da son tarihi
    /// tutulmayıp 24 saatten uzun süredir bekleyen açık sorular. Süresi dolmuş soru cevaplanamadığı için dahil değildir.
    /// </summary>
    public static IQueryable<MarketplaceQuestion> WhereUrgent(this IQueryable<MarketplaceQuestion> query, DateTime utcNow)
    {
        var deadlineLimit = utcNow.Add(MarketplaceQuestionUrgency.Window);
        var waitingSince = utcNow.Subtract(MarketplaceQuestionUrgency.Window);
        return query.WhereOpen().Where(q => q.ExpireDate != null
            ? q.ExpireDate > utcNow && q.ExpireDate <= deadlineLimit
            : q.QuestionDate <= waitingSince);
    }

    /// <summary>Cevabın pazaryerine yetişmesi için son tarihe en az bu kadar kalmalı (otomatik ve toplu gönderim).</summary>
    public static readonly TimeSpan SendExpiryMargin = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Test modunda hazırlanıp gönderilmeyi bekleyen AI cevabı olan, hâlâ cevaplanabilir sorular: açık ve son tarihine
    /// <see cref="SendExpiryMargin"/>'dan fazla kalan (son tarihi tutulmayan soru dahil).
    /// </summary>
    public static IQueryable<MarketplaceQuestion> WhereTestDraftPending(
        this IQueryable<MarketplaceQuestion> query, IQueryable<MarketplaceQuestionAiDraft> drafts, DateTime utcNow)
    {
        var minExpireDate = utcNow.Add(SendExpiryMargin);
        return query.WhereOpen()
            .Where(q => q.ExpireDate == null || q.ExpireDate > minExpireDate)
            .Where(q => drafts.Any(d => d.QuestionId == q.Id
                && d.IsTestMode
                && d.Status == MarketplaceQuestionAiDraftStatuses.PendingReview));
    }

    /// <summary>Son tarihi en yakın önce; son tarihi tutulmayan soru, soru tarihinden 24 saat sonrasına göre sıralanır.</summary>
    public static IOrderedQueryable<MarketplaceQuestion> OrderByDeadline(this IQueryable<MarketplaceQuestion> query)
    {
        var windowHours = MarketplaceQuestionUrgency.Window.TotalHours;
        return query
            .OrderBy(q => q.ExpireDate ?? q.QuestionDate.AddHours(windowHours))
            .ThenBy(q => q.QuestionDate);
    }
}
