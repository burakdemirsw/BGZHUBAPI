using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.CompanyReport;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Şirket Raporları: Sipariş Takip &amp; İade. Sayılar uygulamanın kendi raporuyla (<see cref="WmsReturnClaimReportBuilder"/>)
    /// aynı kuralladır; dönem talep tarihine göredir.
    /// </summary>
    public sealed class WmsReturnClaimCompanyReportSource(WmsHubDbContext context) : ICompanyReportSource
    {
        /// <summary>dbo.WmsReturnClaimStatus: 4 Kabul edildi.</summary>
        private const byte AcceptedStatusCode = 4;
        /// <summary>dbo.WmsReturnClaimStatus: 5 Reddedildi.</summary>
        private const byte RejectedStatusCode = 5;
        /// <summary>dbo.WmsReturnClaimStatus: 9 İptal.</summary>
        private const byte CancelledStatusCode = 9;

        private const decimal MinutesPerHour = 60m;

        private const string Claims = "claims";
        private const string Accepted = "accepted";
        private const string Rejected = "rejected";
        private const string Cancelled = "cancelled";
        private const string Decided = "decided";
        private const string DecisionHours = "decisionHours";

        /// <inheritdoc />
        public string AppCode => AppCodes.OrderTracking;

        /// <inheritdoc />
        public IReadOnlyList<CompanyReportMetric> Metrics { get; } =
        [
            new(Claims, "İade / değişim talebi", "Dönemde açılan talep", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Claims]),
            new("open", "Bekleyen", "Henüz sonuçlanmamış talep", CompanyReportFormats.Count, null,
                s => s[Claims] - s[Accepted] - s[Rejected] - s[Cancelled]),
            new(Accepted, "Kabul edilen", "Kabul edilen talep", CompanyReportFormats.Count, null, s => s[Accepted]),
            new(Rejected, "Reddedilen", "Reddedilen talep", CompanyReportFormats.Count, null, s => s[Rejected]),
            new(Cancelled, "İptal", "İptal edilen talep", CompanyReportFormats.Count, null, s => s[Cancelled]),
            new("averageDecisionHours", "Ort. karar süresi", "Talebin açılmasından kabul / ret kararına geçen ortalama süre",
                CompanyReportFormats.Hours, CompanyReportGoals.Down, s => s.Average(DecisionHours, Decided)),
        ];

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<Guid, CompanyReportSums>> ReadAsync(CompanyReportPeriod period, CancellationToken cancellationToken = default)
        {
            var rows = await context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.ClaimDate >= period.FromUtc && c.ClaimDate < period.ToUtc)
                .GroupBy(c => c.CompanyId)
                .Select(g => new
                {
                    CompanyId = g.Key,
                    Claims = g.Count(),
                    Accepted = g.Count(c => c.StatusCode == AcceptedStatusCode),
                    Rejected = g.Count(c => c.StatusCode == RejectedStatusCode),
                    Cancelled = g.Count(c => c.StatusCode == CancelledStatusCode),
                    Decided = g.Count(c => (c.StatusCode == AcceptedStatusCode || c.StatusCode == RejectedStatusCode) && c.DecidedDate >= c.ClaimDate),
                    DecisionMinutes = g.Sum(c => (c.StatusCode == AcceptedStatusCode || c.StatusCode == RejectedStatusCode) && c.DecidedDate >= c.ClaimDate
                        ? (long)EF.Functions.DateDiffMinute(c.ClaimDate, c.DecidedDate!.Value)
                        : 0L),
                })
                .ToListAsync(cancellationToken);

            return rows.ToDictionary(r => r.CompanyId, r => new CompanyReportSums
            {
                [Claims] = r.Claims,
                [Accepted] = r.Accepted,
                [Rejected] = r.Rejected,
                [Cancelled] = r.Cancelled,
                [Decided] = r.Decided,
                [DecisionHours] = r.DecisionMinutes / MinutesPerHour,
            });
        }

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<Guid, DateTime>> ReadLastActivityAsync(CancellationToken cancellationToken = default)
            => await context.Set<WmsReturnClaim>().AsNoTracking()
                .GroupBy(c => c.CompanyId)
                .Select(g => new { CompanyId = g.Key, Date = g.Max(c => c.ClaimDate) })
                .ToDictionaryAsync(g => g.CompanyId, g => g.Date, cancellationToken);
    }
}
