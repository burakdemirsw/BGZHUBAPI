using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;
using Statuses = OrderSms.Domain.Constants.OrderSmsCodes.MessageStatuses;

namespace OrderSms.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OrderSmsReportService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsMessage> messageRepository,
    ICompanyAccessService companyAccess) : IOrderSmsReportService
{
    /// <summary>Aralık verilmezse son bu kadar gün (bugün dahil).</summary>
    private const int DefaultDays = 30;

    private const int MaxDays = 366;

    private const int MaxReasons = 10;

    /// <inheritdoc />
    public async Task<OrderSmsReportResponse> GetAsync(Guid userId, OrderSmsReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await ResolveCompanyIdAsync(userId, request.CompanyId, cancellationToken);

        var today = OrderSmsTime.UtcToTurkey(DateTime.UtcNow).Date;
        var end = (request.EndDate ?? today).Date;
        var start = (request.StartDate ?? end.AddDays(-(DefaultDays - 1))).Date;
        if (start > end || (end - start).TotalDays + 1 > MaxDays)
            throw OrderSmsErrors.ReportRangeInvalid(MaxDays);

        // Panel günleri Türkiye saatiyle seçer; kayıtlar UTC tutulur. Bitiş günü dahildir.
        var startUtc = OrderSmsTime.TurkeyToUtc(start);
        var endUtc = OrderSmsTime.TurkeyToUtc(end.AddDays(1));
        var query = messageRepository.GetWhere(
            m => m.CompanyId == companyId && m.CreatedDate >= startUtc && m.CreatedDate < endUtc,
            tracking: false);

        // Gün kırılımı veritabanında Türkiye gününe göre yapılır.
        var offsetMinutes = OrderSmsTime.OffsetMinutes();
        var daily = await query
            .GroupBy(m => m.CreatedDate.AddMinutes(offsetMinutes).Date)
            .Select(g => new
            {
                Day = g.Key,
                Sent = g.Count(x => x.StatusCode == Statuses.Sent),
                Failed = g.Count(x => x.StatusCode == Statuses.Failed),
                Pending = g.Count(x => x.StatusCode == Statuses.Sending || x.StatusCode == Statuses.WaitingTracking || x.StatusCode == Statuses.Held),
            })
            .ToListAsync(cancellationToken);

        var byStatus = await query
            .GroupBy(m => m.ProviderStatusCode)
            .Select(g => new
            {
                Code = g.Key,
                Name = g.Max(x => x.ProviderStatusName),
                Total = g.Count(),
                Sent = g.Count(x => x.StatusCode == Statuses.Sent),
                Failed = g.Count(x => x.StatusCode == Statuses.Failed),
                Pending = g.Count(x => x.StatusCode == Statuses.Sending || x.StatusCode == Statuses.WaitingTracking || x.StatusCode == Statuses.Held),
            })
            .ToListAsync(cancellationToken);

        var reasons = await query
            .Where(m => m.StatusCode == Statuses.Failed)
            .GroupBy(m => m.ErrorMessage)
            .Select(g => new { Reason = g.Key, Count = g.Count() })
            .OrderByDescending(r => r.Count)
            .Take(MaxReasons)
            .ToListAsync(cancellationToken);

        var byProvider = await query
            .GroupBy(m => m.SmsProviderCode)
            .Select(g => new
            {
                Code = g.Key,
                Total = g.Count(),
                Sent = g.Count(x => x.StatusCode == Statuses.Sent),
                Failed = g.Count(x => x.StatusCode == Statuses.Failed),
            })
            .ToListAsync(cancellationToken);

        // Kaydı olmayan günler de sıfırla döner (grafik boşluksuz çizilsin).
        var dailyMap = daily.ToDictionary(d => d.Day.Date);
        var days = new List<OrderSmsReportDay>();
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            days.Add(dailyMap.TryGetValue(day, out var d)
                ? new OrderSmsReportDay(day, d.Sent, d.Failed, d.Pending)
                : new OrderSmsReportDay(day, 0, 0, 0));
        }

        var sent = daily.Sum(d => d.Sent);
        var failed = daily.Sum(d => d.Failed);
        var pending = daily.Sum(d => d.Pending);

        return new OrderSmsReportResponse(
            start,
            end,
            new OrderSmsReportTotals(sent + failed + pending, sent, failed, pending),
            days,
            byStatus
                .OrderByDescending(s => s.Total)
                .Select(s => new OrderSmsReportStatusRow(
                    s.Code, string.IsNullOrWhiteSpace(s.Name) ? s.Code : s.Name, s.Total, s.Sent, s.Failed, s.Pending))
                .ToList(),
            reasons
                .Select(r => new OrderSmsReportReasonRow(string.IsNullOrWhiteSpace(r.Reason) ? "Nedeni bilinmiyor" : r.Reason, r.Count))
                .ToList(),
            byProvider
                .OrderByDescending(p => p.Total)
                .Select(p => new OrderSmsReportProviderRow(p.Code, p.Total, p.Sent, p.Failed))
                .ToList());
    }

    private async Task<Guid> ResolveCompanyIdAsync(Guid userId, Guid? requestedCompanyId, CancellationToken cancellationToken)
    {
        if (requestedCompanyId is not { } requested)
            return await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);

        await companyAccess.EnsureCanAccessCompanyAsync(userId, requested, cancellationToken);
        return requested;
    }
}
