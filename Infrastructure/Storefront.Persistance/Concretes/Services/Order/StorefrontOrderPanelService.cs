using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <inheritdoc />
public class StorefrontOrderPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    StorefrontOrderPanelReader reader,
    StorefrontSiteCardOrderReader siteCardOrders) : IStorefrontOrderPanelService
{
    private const int MaxPageSize = 100;

    /// <summary>İstekteki durum adı → kayıttaki kod.</summary>
    private static readonly Dictionary<string, byte> StatusCodes =
        new[] { StorefrontCodes.OrderStatuses.Sent, StorefrontCodes.OrderStatuses.Sending, StorefrontCodes.OrderStatuses.Failed }
            .ToDictionary(StorefrontConversationRules.OrderStatusName, StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    /// <remarks>
    /// Liste iki kaynaktandır: sohbetten verilen siparişler ve sitede kartla ödenenler (<see cref="StorefrontSiteCardOrderReader"/>).
    /// İkisinden istenen sayfanın sonuna kadar olan satırların tarihi okunur, birleştirilip sayfa ayrılır, sonra yalnız o sayfanın
    /// satırları doldurulur.
    /// </remarks>
    public async Task<StorefrontOrderListResponse> GetListAsync(Guid userId, StorefrontOrderListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);
        var period = StorefrontPanelPeriod.Create(request.StartDate, request.EndDate);
        var search = StorefrontPanelSearch.Parse(request.Search);

        // Ödemesi tamamlanmamış sipariş Taslak Siparişler'dedir ("Ödemede Bıraktı").
        var companyOrders = orderRepository.GetWhere(
            o => o.CompanyId == companyId && o.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment, tracking: false);
        var filtered = ApplySearch(ApplyPeriod(companyOrders, period), search);
        var siteOrders = siteCardOrders.Query(companyId, period, search);

        var statusCounts = await filtered
            .GroupBy(o => o.StatusCode)
            .Select(g => new { StatusCode = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.StatusCode, g => g.Count, cancellationToken);
        var sitePaidCount = await siteOrders.CountAsync(cancellationToken);
        var counts = new StorefrontOrderCountsResponse(
            statusCounts.Values.Sum() + sitePaidCount,
            statusCounts.GetValueOrDefault(StorefrontCodes.OrderStatuses.Sent),
            statusCounts.GetValueOrDefault(StorefrontCodes.OrderStatuses.Sending),
            statusCounts.GetValueOrDefault(StorefrontCodes.OrderStatuses.Failed),
            sitePaidCount);

        var status = request.Status?.Trim() ?? string.Empty;
        var isSitePaid = string.Equals(status, StorefrontPlacedOrderStatuses.SitePaid, StringComparison.OrdinalIgnoreCase);
        var hasChatStatus = StatusCodes.TryGetValue(status, out var statusCode);
        var query = hasChatStatus ? filtered.Where(o => o.StatusCode == statusCode) : filtered;
        var totalCount = isSitePaid ? sitePaidCount : hasChatStatus ? statusCounts.GetValueOrDefault(statusCode) : counts.All;

        var take = page * pageSize;
        var chatKeys = isSitePaid
            ? []
            : await query
                .OrderByDescending(o => o.CreatedDate)
                .ThenBy(o => o.Id)
                .Take(take)
                .Select(o => new OrderKey(o.Id, o.CreatedDate, false))
                .ToListAsync(cancellationToken);
        var siteKeys = hasChatStatus
            ? []
            : await siteOrders
                .OrderByDescending(a => a.CreatedDate)
                .ThenBy(a => a.Id)
                .Take(take)
                .Select(a => new OrderKey(a.Id, a.CreatedDate, true))
                .ToListAsync(cancellationToken);
        var pageKeys = chatKeys
            .Concat(siteKeys)
            .OrderByDescending(k => k.CreatedDate)
            .ThenBy(k => k.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var chatIds = pageKeys.Where(k => !k.IsSite).Select(k => k.Id).ToList();
        var chatItems = await ReadChatItemsAsync(companyId, chatIds, cancellationToken);
        var siteItems = await siteCardOrders.GetListItemsAsync(
            companyId, pageKeys.Where(k => k.IsSite).Select(k => k.Id).ToList(), cancellationToken);
        var items = pageKeys
            .Select(k => k.IsSite ? siteItems.GetValueOrDefault(k.Id) : chatItems.GetValueOrDefault(k.Id))
            .OfType<StorefrontOrderListItemResponse>()
            .ToList();

        return new StorefrontOrderListResponse(items, totalCount, counts);
    }

    /// <summary>Sohbetten verilen siparişlerin listedeki satırları.</summary>
    private async Task<Dictionary<Guid, StorefrontOrderListItemResponse>> ReadChatItemsAsync(
        Guid companyId, List<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
            return [];

        var rows = await orderRepository
            .GetWhere(o => o.CompanyId == companyId && ids.Contains(o.Id), tracking: false)
            .Select(o => new
            {
                o.Id,
                o.SessionId,
                o.CustomerId,
                o.StatusCode,
                o.ExternalOrderNumber,
                ItemCount = o.Lines.Sum(l => l.Quantity),
                o.GrandTotal,
                o.CurrencyCode,
                o.PaymentMethodCode,
                o.CreatedDate,
            })
            .ToListAsync(cancellationToken);

        var contacts = await reader.GetContactsAsync(rows.Select(r => r.CustomerId), cancellationToken);
        var paymentNames = await reader.GetPaymentMethodNamesAsync(cancellationToken);
        var payments = await reader.GetPaymentsAsync(
            rows.Where(r => r.PaymentMethodCode == StorefrontCodes.PaymentMethods.CardOnline).Select(r => r.Id), cancellationToken);
        var cancelStatuses = await reader.GetCancelStatusesAsync(companyId, rows.Select(r => r.ExternalOrderNumber), cancellationToken);
        var channels = await reader.GetChannelCodesAsync(rows.Select(r => r.SessionId), cancellationToken);
        return rows.ToDictionary(r => r.Id, r =>
        {
            var contact = contacts.GetValueOrDefault(r.CustomerId);
            return new StorefrontOrderListItemResponse(
                r.Id,
                r.SessionId,
                StorefrontConversationRules.OrderStatusName(r.StatusCode),
                r.ExternalOrderNumber,
                contact?.FullName,
                contact?.Phone,
                r.ItemCount,
                r.GrandTotal,
                r.CurrencyCode,
                paymentNames.GetValueOrDefault(r.PaymentMethodCode),
                r.CreatedDate,
                payments[r.Id].LastOrDefault(p => p.PaidDate is not null)?.Status,
                cancelStatuses.GetValueOrDefault(r.ExternalOrderNumber ?? string.Empty),
                channels.GetValueOrDefault(r.SessionId));
        });
    }

    /// <inheritdoc />
    public async Task<StorefrontOrderDetailResponse> GetDetailAsync(Guid userId, StorefrontOrderIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var order = await orderRepository
            .GetWhere(o => o.Id == request.Id && o.CompanyId == companyId && o.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment, tracking: false)
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(cancellationToken);
        if (order is null)
            return await siteCardOrders.GetDetailAsync(companyId, request.Id, cancellationToken) ?? throw StorefrontErrors.OrderNotFound;

        var contacts = await reader.GetContactsAsync([order.CustomerId], cancellationToken);
        var contact = contacts.GetValueOrDefault(order.CustomerId);
        var paymentNames = await reader.GetPaymentMethodNamesAsync(cancellationToken);
        var payments = order.PaymentMethodCode == StorefrontCodes.PaymentMethods.CardOnline
            ? (await reader.GetPaymentsAsync([order.Id], cancellationToken))[order.Id].ToList()
            : [];

        return new StorefrontOrderDetailResponse(
            order.Id,
            order.SessionId,
            StorefrontConversationRules.OrderStatusName(order.StatusCode),
            order.ExternalOrderNumber,
            contact?.FullName,
            contact?.Phone,
            contact?.Email,
            await reader.GetAddressAsync(order.ShippingAddressId, cancellationToken),
            paymentNames.GetValueOrDefault(order.PaymentMethodCode),
            order.ProductTotal,
            order.ShippingTotal,
            order.PaymentFee,
            order.GrandTotal,
            order.CurrencyCode,
            order.CustomerNote,
            order.ErrorMessage,
            order.CreatedDate,
            order.SentDate,
            order.Lines
                .OrderBy(l => l.ProductName, StringComparer.Ordinal)
                .ThenBy(l => l.VariantDescription, StringComparer.Ordinal)
                .Select(l => new StorefrontOrderPanelLineResponse(
                    l.ProductName, l.VariantDescription, l.StockCode, ImageUrl: null, ProductUrl: null, l.Quantity, l.UnitPrice, l.LineTotal))
                .ToList(),
            payments,
            order.DiscountTotal,
            order.CouponCode,
            (await reader.GetChannelCodesAsync([order.SessionId], cancellationToken)).GetValueOrDefault(order.SessionId));
    }

    private static IQueryable<StorefrontOrder> ApplyPeriod(IQueryable<StorefrontOrder> query, StorefrontPanelPeriod period)
    {
        if (period.From is { } from)
            query = query.Where(o => o.CreatedDate >= from);
        if (period.To is { } to)
            query = query.Where(o => o.CreatedDate < to);
        return query;
    }

    /// <summary>Sipariş no, müşteri adı, telefon / e-posta ve ürün adında arar.</summary>
    private IQueryable<StorefrontOrder> ApplySearch(IQueryable<StorefrontOrder> query, StorefrontPanelSearch? search)
    {
        if (search is null)
            return query;

        var term = search.Term;
        var hasDigits = search.Digits is not null;
        var digits = search.Digits ?? string.Empty;
        var customers = customerRepository.GetAll(tracking: false);
        var communications = communicationRepository.GetAll(tracking: false);
        return query.Where(o =>
            (o.ExternalOrderNumber != null && o.ExternalOrderNumber.Contains(term))
            || customers.Any(c => c.Id == o.CustomerId && (c.FirstName + " " + c.LastName).Contains(term))
            || communications.Any(c => c.CustomerId == o.CustomerId
                && (c.CommAddress.Contains(term) || (hasDigits && c.NormalizedAddress.Contains(digits))))
            || o.Lines.Any(l => l.ProductName.Contains(term)));
    }

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    /// <summary>Listedeki bir satırın sırası; IsSite sitede kartla ödenen sipariştir.</summary>
    private sealed record OrderKey(Guid Id, DateTime CreatedDate, bool IsSite);
}
