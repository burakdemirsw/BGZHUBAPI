using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Application.DTOs.Billing;
using global::Application.DTOs.CompanyReport;
using global::Application.Services;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Report;

/// <summary>
/// Şirket Raporları: Web Sitesi AI Asistanı. Sayılar uygulamanın kendi raporuyla (<see cref="StorefrontReportService"/>,
/// <see cref="StorefrontReportSalesReader"/>) aynı kuralladır: ziyaretçinin dönemde yazdığı sohbet sayılır, satışa yalnız
/// kesin eşleşen ve iptal / iade olmayan siparişler girer.
/// </summary>
public sealed class StorefrontCompanyReportSource(
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository) : ICompanyReportSource
{
    private const string Conversations = "conversations";
    private const string AiOnly = "aiOnly";
    private const string Operator = "operator";
    private const string Unanswered = "unanswered";
    private const string VisitorMessages = "visitorMessages";
    private const string Orders = "orders";
    private const string Revenue = "revenue";

    /// <inheritdoc />
    public string AppCode => AppCodes.StorefrontAssistant;

    /// <inheritdoc />
    public IReadOnlyList<CompanyReportMetric> Metrics { get; } =
    [
        new(Conversations, "Sohbet", "Ziyaretçinin dönemde yazdığı sohbet", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Conversations]),
        new("aiRate", "AI'ın tek başına çözdüğü", "Temsilciye gitmeden yalnız asistanın cevapladığı sohbetlerin payı",
            CompanyReportFormats.Percent, CompanyReportGoals.Up, s => s.Percent(AiOnly, Conversations)),
        new(Operator, "Temsilciye giden", "Temsilcinin yazdığı ya da yetkili bekleyen sohbet", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Operator]),
        new(Unanswered, "Cevapsız", "Ne asistanın ne temsilcinin cevap yazdığı sohbet", CompanyReportFormats.Count, CompanyReportGoals.Down, s => s[Unanswered]),
        new(VisitorMessages, "Ziyaretçi mesajı", "Ziyaretçilerin yazdığı mesaj", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[VisitorMessages]),
        new(Orders, "Sipariş", "Sohbette ya da sohbetten sonra sitede verilen sipariş", CompanyReportFormats.Count, CompanyReportGoals.Up, s => s[Orders]),
        new(Revenue, "Satış", "Bu siparişlerin tutarı; iptal ve iade edilenler sayılmaz", CompanyReportFormats.Money, CompanyReportGoals.Up, s => s[Revenue]),
    ];

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, CompanyReportSums>> ReadAsync(CompanyReportPeriod period, CancellationToken cancellationToken = default)
    {
        var companies = new Dictionary<Guid, CompanyReportSums>();
        foreach (var part in new[] { await ReadConversationsAsync(period, cancellationToken), await ReadSalesAsync(period, cancellationToken) })
        {
            foreach (var (companyId, sums) in part)
            {
                if (companies.TryGetValue(companyId, out var company))
                    company.Add(sums);
                else
                    companies[companyId] = sums;
            }
        }
        return companies;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, DateTime>> ReadLastActivityAsync(CancellationToken cancellationToken = default)
        => await sessionRepository
            .GetWhere(s => s.LastMessageDate != null, tracking: false)
            .GroupBy(s => s.CompanyId)
            .Select(g => new { CompanyId = g.Key, Date = g.Max(s => s.LastMessageDate)!.Value })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Date, cancellationToken);

    private async Task<Dictionary<Guid, CompanyReportSums>> ReadConversationsAsync(CompanyReportPeriod period, CancellationToken cancellationToken)
    {
        var sessions = await messageRepository
            .GetWhere(m => m.CreatedDate >= period.FromUtc && m.CreatedDate < period.ToUtc, tracking: false)
            .Join(
                sessionRepository.GetAll(tracking: false),
                m => m.SessionId,
                s => s.Id,
                (m, s) => new { s.CompanyId, m.SessionId, m.RoleCode, IsWaiting = s.OperatorRequestedDate != null })
            .GroupBy(r => new { r.CompanyId, r.SessionId, r.IsWaiting })
            .Select(g => new
            {
                g.Key.CompanyId,
                g.Key.IsWaiting,
                Visitor = g.Count(r => r.RoleCode == StorefrontCodes.MessageRoles.Visitor),
                Assistant = g.Count(r => r.RoleCode == StorefrontCodes.MessageRoles.Assistant),
                Operator = g.Count(r => r.RoleCode == StorefrontCodes.MessageRoles.Operator),
            })
            .Where(r => r.Visitor > 0)
            .ToListAsync(cancellationToken);

        return sessions
            .GroupBy(s => s.CompanyId)
            .ToDictionary(g => g.Key, g => new CompanyReportSums
            {
                [Conversations] = g.Count(),
                [VisitorMessages] = g.Sum(s => s.Visitor),
                [Operator] = g.Count(s => s.Operator > 0 || s.IsWaiting),
                [AiOnly] = g.Count(s => s.Operator == 0 && !s.IsWaiting && s.Assistant > 0),
                [Unanswered] = g.Count(s => s.Operator == 0 && !s.IsWaiting && s.Assistant == 0),
            });
    }

    private async Task<Dictionary<Guid, CompanyReportSums>> ReadSalesAsync(CompanyReportPeriod period, CancellationToken cancellationToken)
    {
        var inChat = await orderRepository
            .GetWhere(
                o => o.StatusCode == StorefrontCodes.OrderStatuses.Sent
                    && (o.SentDate ?? o.CreatedDate) >= period.FromUtc && (o.SentDate ?? o.CreatedDate) < period.ToUtc,
                tracking: false)
            .GroupBy(o => o.CompanyId)
            .Select(g => new { CompanyId = g.Key, Orders = g.Count(), Revenue = (decimal?)g.Sum(o => o.GrandTotal) ?? 0 })
            .ToListAsync(cancellationToken);

        var certain = StorefrontAttributionCodes.MatchTypes.Certain;
        var excluded = StorefrontAttributionCodes.ExcludedTicimaxStatuses;
        var onSite = await attributedRepository
            .GetWhere(
                a => a.CreatedDate >= period.FromUtc && a.CreatedDate < period.ToUtc
                    && certain.Contains(a.MatchType)
                    && (a.ExternalStatusCode == null || !excluded.Contains(a.ExternalStatusCode.Value)),
                tracking: false)
            .GroupBy(a => a.CompanyId)
            .Select(g => new { CompanyId = g.Key, Orders = g.Count(), Revenue = (decimal?)g.Sum(a => a.Amount) ?? 0 })
            .ToListAsync(cancellationToken);

        return inChat.Concat(onSite)
            .GroupBy(r => r.CompanyId)
            .ToDictionary(g => g.Key, g => new CompanyReportSums { [Orders] = g.Sum(r => r.Orders), [Revenue] = g.Sum(r => r.Revenue) });
    }
}
