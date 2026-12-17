using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.CompanyReport;
using Application.Services;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Şirket Raporları: Soru &amp; Cevap Merkezi. Sayılar uygulamanın kendi raporuyla (<see cref="MarketplaceQuestionReportService"/>)
/// aynı kuralladır: dönem soru tarihine göredir, sorunun kaynağı ve süresi ilk reddedilmemiş cevabınınkidir.
/// </summary>
public sealed class MarketplaceQuestionCompanyReportSource(IMarketplaceQuestionRepository questionRepository) : ICompanyReportSource
{
    private const string ExpiredStatusCode = "CLOSED";

    private const string Questions = "questions";
    private const string Answered = "answered";
    private const string AiAnswered = "aiAnswered";
    private const string AnswerMinutes = "answerMinutes";
    private const string Open = "open";
    private const string Urgent = "urgent";
    private const string Expired = "expired";
    private const string Rejected = "rejected";

    /// <inheritdoc />
    public string AppCode => AppCodes.MarketplaceQuestions;

    /// <inheritdoc />
    public IReadOnlyList<CompanyReportMetric> Metrics { get; } =
    [
        new(Questions, "Soru", "Dönemde pazaryerlerinden gelen soru", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Questions]),
        new("answerRate", "Cevaplanan", "Cevaplanmış soruların payı", CompanyReportFormats.Percent, null, s => s.Percent(Answered, Questions)),
        new(Open, "Bekleyen", "Hâlâ cevap bekleyen soru", CompanyReportFormats.Count, null, s => s[Open]),
        new(Urgent, "Acil", "Süresi 24 saat içinde dolacak ya da 24 saatten uzun süredir bekleyen soru", CompanyReportFormats.Count, null, s => s[Urgent]),
        new("aiRate", "AI ile cevaplanan", "Cevaplananlar içinde otomatik gönderilen ya da AI taslağından gönderilenlerin payı",
            CompanyReportFormats.Percent, CompanyReportGoals.Up, s => s.Percent(AiAnswered, Answered)),
        new("averageMinutes", "Ort. cevap süresi", "Sorunun gelmesinden ilk cevaba geçen ortalama süre",
            CompanyReportFormats.Minutes, CompanyReportGoals.Down, s => s.Average(AnswerMinutes, Answered)),
        new(Expired, "Süresi dolan", "Cevaplanmadan süresi dolan soru", CompanyReportFormats.Count, CompanyReportGoals.Down, s => s[Expired]),
        new(Rejected, "Reddedilen cevap", "Pazaryerinin yayınlamadığı cevap", CompanyReportFormats.Count, CompanyReportGoals.Down, s => s[Rejected]),
    ];

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, CompanyReportSums>> ReadAsync(CompanyReportPeriod period, CancellationToken cancellationToken = default)
    {
        var query = questionRepository.GetWhere(q => q.QuestionDate >= period.FromUtc && q.QuestionDate < period.ToUtc, tracking: false);
        var rows = await query
            .Select(q => new
            {
                q.CompanyId,
                q.QuestionDate,
                q.StatusCode,
                IsOpen = q.Status != null && q.Status.IsOpen,
                FirstAnswer = q.Answers
                    .Where(a => !a.IsRejected)
                    .OrderBy(a => a.AnswerDate ?? a.CreatedDate)
                    .Select(a => new { Date = a.AnswerDate ?? a.CreatedDate, a.Source })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var urgent = await query
            .WhereUrgent(DateTime.UtcNow)
            .GroupBy(q => q.CompanyId)
            .Select(g => new { CompanyId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Count, cancellationToken);

        var rejected = await query
            .SelectMany(q => q.Answers.Where(a => a.IsRejected), (q, a) => q.CompanyId)
            .GroupBy(companyId => companyId)
            .Select(g => new { CompanyId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Count, cancellationToken);

        return rows
            .GroupBy(r => r.CompanyId)
            .ToDictionary(g => g.Key, g =>
            {
                var answered = g.Where(r => r.FirstAnswer is not null).ToList();
                return new CompanyReportSums
                {
                    [Questions] = g.Count(),
                    [Answered] = answered.Count,
                    [AiAnswered] = answered.Count(r => r.FirstAnswer!.Source is MarketplaceQuestionAnswerSources.AiAuto or MarketplaceQuestionAnswerSources.AiAssisted),
                    [AnswerMinutes] = (decimal)answered.Sum(r => Math.Max(0, (r.FirstAnswer!.Date - r.QuestionDate).TotalMinutes)),
                    [Open] = g.Count(r => r.IsOpen),
                    [Urgent] = urgent.GetValueOrDefault(g.Key),
                    [Expired] = g.Count(r => !r.IsOpen && r.StatusCode == ExpiredStatusCode && r.FirstAnswer is null),
                    [Rejected] = rejected.GetValueOrDefault(g.Key),
                };
            });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, DateTime>> ReadLastActivityAsync(CancellationToken cancellationToken = default)
        => await questionRepository
            .GetAll(tracking: false)
            .GroupBy(q => q.CompanyId)
            .Select(g => new { CompanyId = g.Key, Date = g.Max(q => q.QuestionDate) })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Date, cancellationToken);
}
