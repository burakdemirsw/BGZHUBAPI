using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Application.DTOs.Billing;
using global::Application.DTOs.CompanyReport;
using global::Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.Repositories;
using OrderSms.Domain.Entities;
using Statuses = OrderSms.Domain.Constants.OrderSmsCodes.MessageStatuses;

namespace OrderSms.Persistance.Concretes.Services;

/// <summary>Şirket Raporları: E-Ticaret SMS. Sayılar uygulamanın kendi raporuyla (<see cref="OrderSmsReportService"/>) aynı kuralladır.</summary>
public sealed class OrderSmsCompanyReportSource(IOrderSmsRepository<OrderSmsMessage> messageRepository) : ICompanyReportSource
{
    private const string Messages = "messages";
    private const string Sent = "sent";
    private const string Failed = "failed";
    private const string Completed = "completed";

    /// <inheritdoc />
    public string AppCode => AppCodes.OrderSms;

    /// <inheritdoc />
    public IReadOnlyList<CompanyReportMetric> Metrics { get; } =
    [
        new(Sent, "Gönderilen SMS", "Operatörün kabul ettiği SMS", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Sent]),
        new("successRate", "Başarı oranı", "Gönderimi denenen SMS'lerin gönderilenleri", CompanyReportFormats.Percent, CompanyReportGoals.Up,
            s => s.Percent(Sent, Completed)),
        new(Failed, "Gönderilemeyen", "Gönderimi başarısız olan SMS", CompanyReportFormats.Count, CompanyReportGoals.Down, s => s[Failed]),
        new("pending", "Bekleyen", "Kargo takip numarası ya da gönderim sırası bekleyen SMS", CompanyReportFormats.Count, null,
            s => s[Messages] - s[Completed]),
    ];

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, CompanyReportSums>> ReadAsync(CompanyReportPeriod period, CancellationToken cancellationToken = default)
    {
        var rows = await messageRepository
            .GetWhere(m => m.CreatedDate >= period.FromUtc && m.CreatedDate < period.ToUtc, tracking: false)
            .GroupBy(m => m.CompanyId)
            .Select(g => new
            {
                CompanyId = g.Key,
                Total = g.Count(),
                Sent = g.Count(x => x.StatusCode == Statuses.Sent),
                Failed = g.Count(x => x.StatusCode == Statuses.Failed),
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.CompanyId, r => new CompanyReportSums
        {
            [Messages] = r.Total,
            [Sent] = r.Sent,
            [Failed] = r.Failed,
            [Completed] = r.Sent + r.Failed,
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, DateTime>> ReadLastActivityAsync(CancellationToken cancellationToken = default)
        => await messageRepository
            .GetAll(tracking: false)
            .GroupBy(m => m.CompanyId)
            .Select(g => new { CompanyId = g.Key, Date = g.Max(m => m.CreatedDate) })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Date, cancellationToken);
}
