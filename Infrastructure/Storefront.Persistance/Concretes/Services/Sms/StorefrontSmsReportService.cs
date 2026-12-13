using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Sms;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Conversation;

namespace Storefront.Persistance.Concretes.Services.Sms;

/// <inheritdoc />
public class StorefrontSmsReportService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontSmsMessage> smsRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    StorefrontSessionNameReader nameReader) : IStorefrontSmsReportService
{
    /// <summary>Dönem verilmezse bugünle birlikte son bu kadar gün.</summary>
    private const int DefaultDays = 30;
    private const int MaxDays = 366;
    private const int MaxReasons = 10;
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<StorefrontSmsReportResponse> GetReportAsync(Guid userId, StorefrontSmsReportRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var (start, end) = ResolveRange(request.StartDate, request.EndDate);
        var query = InRange(companyId, start, end);

        var offsetMinutes = StorefrontPanelPeriod.OffsetMinutes(DateTime.UtcNow);
        var daily = await query
            .GroupBy(m => m.CreatedDate.AddMinutes(offsetMinutes).Date)
            .Select(g => new { Day = g.Key, Sent = g.Count(m => m.IsSent), Failed = g.Count(m => !m.IsSent) })
            .ToDictionaryAsync(g => g.Day, cancellationToken);
        var personCount = await query.Where(m => m.IsSent).Select(m => m.Phone).Distinct().CountAsync(cancellationToken);
        var byType = await query
            .GroupBy(m => m.SmsType)
            .Select(g => new { Type = g.Key, Total = g.Count(), Sent = g.Count(m => m.IsSent) })
            .ToListAsync(cancellationToken);
        var byProvider = await query
            .GroupBy(m => m.ProviderCode)
            .Select(g => new { Code = g.Key, Total = g.Count(), Sent = g.Count(m => m.IsSent) })
            .ToListAsync(cancellationToken);
        var reasons = await query
            .Where(m => !m.IsSent)
            .GroupBy(m => m.ErrorMessage)
            .Select(g => new { Reason = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .Take(MaxReasons)
            .ToListAsync(cancellationToken);

        // SMS gitmeyen günler de sıfırla döner; grafikte boşluk kalmaz.
        var days = Enumerable.Range(0, (end - start).Days + 1)
            .Select(i => start.AddDays(i))
            .Select(day => daily.TryGetValue(day, out var d)
                ? new StorefrontSmsReportDay(day, d.Sent, d.Failed)
                : new StorefrontSmsReportDay(day, 0, 0))
            .ToList();
        var sent = days.Sum(d => d.Sent);
        var failed = days.Sum(d => d.Failed);

        return new StorefrontSmsReportResponse(
            start,
            end,
            new StorefrontSmsReportTotals(sent + failed, sent, failed, personCount),
            days,
            byType
                .OrderByDescending(t => t.Total).ThenBy(t => t.Type, StringComparer.Ordinal)
                .Select(t => new StorefrontSmsReportTypeRow(t.Type, t.Total, t.Sent, t.Total - t.Sent))
                .ToList(),
            reasons.Select(r => new StorefrontSmsReportReasonRow(r.Reason, r.Count)).ToList(),
            byProvider
                .OrderByDescending(p => p.Total).ThenBy(p => p.Code, StringComparer.Ordinal)
                .Select(p => new StorefrontSmsReportProviderRow(p.Code, p.Total, p.Sent, p.Total - p.Sent))
                .ToList());
    }

    /// <inheritdoc />
    public async Task<StorefrontSmsListResponse> GetListAsync(Guid userId, StorefrontSmsListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var (start, end) = ResolveRange(request.StartDate, request.EndDate);
        var query = ApplyFilters(InRange(companyId, start, end), request);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(m => m.CreatedDate)
            .ThenBy(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var names = await nameReader.GetNamesAsync(rows.Select(m => m.SessionId), cancellationToken);
        var items = rows
            .Select(m => new StorefrontSmsListItemResponse(
                m.Id,
                m.SessionId,
                m.SmsType,
                names.GetValueOrDefault(m.SessionId),
                "0" + m.Phone,
                m.Message,
                m.ProviderCode,
                m.IsSent ? StorefrontSmsPanelStatuses.Sent : StorefrontSmsPanelStatuses.Failed,
                m.ErrorMessage,
                m.CreatedDate))
            .ToList();
        return new StorefrontSmsListResponse(items, totalCount);
    }

    private static (DateTime Start, DateTime End) ResolveRange(DateTime? startDate, DateTime? endDate)
    {
        var end = (endDate ?? StorefrontPanelPeriod.Today(DateTime.UtcNow)).Date;
        var start = (startDate ?? end.AddDays(1 - DefaultDays)).Date;
        if (start > end || (end - start).Days + 1 > MaxDays)
            throw StorefrontErrors.SmsReportRangeInvalid(MaxDays);
        return (start, end);
    }

    private IQueryable<StorefrontSmsMessage> InRange(Guid companyId, DateTime start, DateTime end)
    {
        var period = StorefrontPanelPeriod.Create(start, end);
        return smsRepository.GetWhere(
            m => m.CompanyId == companyId && m.CreatedDate >= period.From && m.CreatedDate < period.To, tracking: false);
    }

    private IQueryable<StorefrontSmsMessage> ApplyFilters(IQueryable<StorefrontSmsMessage> query, StorefrontSmsListRequest request)
    {
        if (request.Type?.Trim().ToLowerInvariant() is { Length: > 0 } type)
            query = query.Where(m => m.SmsType == type);

        query = request.Status?.Trim().ToLowerInvariant() switch
        {
            StorefrontSmsPanelStatuses.Sent => query.Where(m => m.IsSent),
            StorefrontSmsPanelStatuses.Failed => query.Where(m => !m.IsSent),
            _ => query,
        };

        if (StorefrontPanelSearch.Parse(request.Search) is not { } search)
            return query;

        var term = search.Term;
        var hasDigits = search.Digits is not null;
        var digits = search.Digits ?? string.Empty;
        var sessions = sessionRepository.GetAll(tracking: false);
        var customers = customerRepository.GetAll(tracking: false);
        return query.Where(m =>
            (m.Message != null && m.Message.Contains(term))
            || (hasDigits && m.Phone.Contains(digits))
            || sessions.Any(s => s.Id == m.SessionId
                && ((s.VisitorName != null && s.VisitorName.Contains(term))
                    || customers.Any(c => c.Id == s.CustomerId && (c.FirstName + " " + c.LastName).Contains(term)))));
    }

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
}
