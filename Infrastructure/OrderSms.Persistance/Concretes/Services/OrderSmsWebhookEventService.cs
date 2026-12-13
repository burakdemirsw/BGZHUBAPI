using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Entities;
using OrderSms.Persistance.Concretes.Services.Common;
using EventStatuses = OrderSms.Domain.Constants.OrderSmsCodes.WebhookEventStatuses;

namespace OrderSms.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OrderSmsWebhookEventService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsWebhookEvent> webhookEventRepository,
    IOrderSmsRepository<OrderSmsMessage> messageRepository,
    IOrderSmsRepository<OrderSmsProviderStatus> statusRepository) : IOrderSmsWebhookEventService
{
    private const int MaxPageSize = 100;

    /// <summary>E-Ticaret SMS'i ilgilendiren türler; ürün bildirimleri listelenmez.</summary>
    private static readonly string[] OrderResources =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

    /// <inheritdoc />
    public async Task<PagedResult<OrderSmsWebhookEventResponse>> GetPagedAsync(Guid userId, OrderSmsWebhookEventPagedRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        var events = referenceRepository.GetExtensionWebhookEvents(companyId, OrderResources);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            events = events.Where(e => e.ExternalId != null && e.ExternalId.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.Resource))
        {
            var resource = request.Resource.Trim();
            events = events.Where(e => e.Resource == resource);
        }

        // Panel günleri Türkiye saatiyle seçer; kayıtlar UTC tutulur. Bitiş günü dahildir.
        if (request.StartDate is { } startDate)
        {
            var startUtc = OrderSmsTime.TurkeyToUtc(startDate.Date);
            events = events.Where(e => e.CreatedDate >= startUtc);
        }

        if (request.EndDate is { } endDate)
        {
            var endUtc = OrderSmsTime.TurkeyToUtc(endDate.Date.AddDays(1));
            events = events.Where(e => e.CreatedDate < endUtc);
        }

        // SMS'e alınan bildirimin sonucu kendi kaydındadır; alınmayanınki eklenti katmanının sonucundan çıkar.
        var query =
            from e in events
            join s in webhookEventRepository.GetAll(tracking: false) on e.Id equals s.Id into smsEvents
            from s in smsEvents.DefaultIfEmpty()
            join m in messageRepository.GetAll(tracking: false) on s.OrderSmsMessageId equals (Guid?)m.Id into messages
            from m in messages.DefaultIfEmpty()
            select new
            {
                e.Id,
                e.ProviderCode,
                e.Resource,
                OrderNumber = e.ExternalId,
                OrderStatusCode = s != null ? s.ProviderStatusCode : null,
                StatusCode = s != null ? s.StatusCode
                    : e.StatusCode == ExtensionWebhookCodes.EventStatuses.Rejected
                        || (e.ResultMessage != null && e.ResultMessage.StartsWith(ExtensionWebhookCodes.RejectedMessagePrefix)) ? EventStatuses.Rejected
                    : e.StatusCode == ExtensionWebhookCodes.EventStatuses.Failed ? EventStatuses.Failed
                    : EventStatuses.Skipped,
                ResultMessage = s != null ? s.ResultMessage : e.ResultMessage,
                SmsStatusCode = m != null ? (byte?)m.StatusCode : null,
                TryCount = s != null ? s.TryCount : 0,
                ProcessedDate = s != null ? s.ProcessedDate : null,
                e.Payload,
                e.CreatedDate,
            };

        if (request.StatusCode is { } statusCode)
            query = query.Where(r => r.StatusCode == statusCode);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(r => r.CreatedDate)
            .ThenBy(r => r.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var statusNames = await GetStatusNamesAsync(rows.Select(r => r.ProviderCode).Distinct().ToList(), cancellationToken);

        return PagedResult<OrderSmsWebhookEventResponse>.Create(
            rows.Select(r =>
            {
                var orderStatusCode = string.IsNullOrWhiteSpace(r.OrderStatusCode) ? null : r.OrderStatusCode;
                return new OrderSmsWebhookEventResponse(
                    r.Id,
                    r.Resource,
                    r.OrderNumber,
                    orderStatusCode,
                    orderStatusCode is null ? null : statusNames.GetValueOrDefault((r.ProviderCode, orderStatusCode), orderStatusCode),
                    r.StatusCode,
                    r.ResultMessage,
                    r.SmsStatusCode,
                    r.TryCount,
                    r.ProcessedDate,
                    r.Payload,
                    r.CreatedDate);
            }).ToList(),
            pageNumber,
            pageSize,
            totalCount);
    }

    /// <summary>Sayfadaki sitelerin sipariş durumu adları.</summary>
    private async Task<Dictionary<(string ProviderCode, string StatusCode), string>> GetStatusNamesAsync(
        List<string> providerCodes, CancellationToken cancellationToken)
    {
        if (providerCodes.Count == 0)
            return [];

        var statuses = await statusRepository
            .GetWhere(s => providerCodes.Contains(s.ProviderCode), tracking: false)
            .Select(s => new { s.ProviderCode, s.StatusCode, s.StatusName })
            .ToListAsync(cancellationToken);
        return statuses.ToDictionary(s => (s.ProviderCode, s.StatusCode), s => s.StatusName);
    }
}
