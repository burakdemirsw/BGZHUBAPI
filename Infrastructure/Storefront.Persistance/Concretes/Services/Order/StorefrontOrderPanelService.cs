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
    StorefrontOrderPanelReader reader) : IStorefrontOrderPanelService
{
    private const int MaxPageSize = 100;

    /// <summary>İstekteki durum adı → kayıttaki kod.</summary>
    private static readonly Dictionary<string, byte> StatusCodes =
        new[] { StorefrontCodes.OrderStatuses.Sent, StorefrontCodes.OrderStatuses.Sending, StorefrontCodes.OrderStatuses.Failed }
            .ToDictionary(StorefrontConversationRules.OrderStatusName, StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public async Task<StorefrontOrderListResponse> GetListAsync(Guid userId, StorefrontOrderListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);

        // Ödemesi tamamlanmamış sipariş Taslak Siparişler'dedir ("Ödemede Bıraktı").
        var companyOrders = orderRepository.GetWhere(
            o => o.CompanyId == companyId && o.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment, tracking: false);
        var filtered = ApplySearch(
            ApplyPeriod(companyOrders, StorefrontPanelPeriod.Create(request.StartDate, request.EndDate)),
            StorefrontPanelSearch.Parse(request.Search));

        var statusCounts = await filtered
            .GroupBy(o => o.StatusCode)
            .Select(g => new { StatusCode = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.StatusCode, g => g.Count, cancellationToken);
        var counts = new StorefrontOrderCountsResponse(
            statusCounts.Values.Sum(),
            statusCounts.GetValueOrDefault(StorefrontCodes.OrderStatuses.Sent),
            statusCounts.GetValueOrDefault(StorefrontCodes.OrderStatuses.Sending),
            statusCounts.GetValueOrDefault(StorefrontCodes.OrderStatuses.Failed));

        var query = filtered;
        var totalCount = counts.All;
        if (StatusCodes.TryGetValue(request.Status?.Trim() ?? string.Empty, out var statusCode))
        {
            query = query.Where(o => o.StatusCode == statusCode);
            totalCount = statusCounts.GetValueOrDefault(statusCode);
        }

        var rows = await query
            .OrderByDescending(o => o.CreatedDate)
            .ThenBy(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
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
        var items = rows.Select(r =>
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
                    cancelStatuses.GetValueOrDefault(r.ExternalOrderNumber ?? string.Empty));
            })
            .ToList();

        return new StorefrontOrderListResponse(items, totalCount, counts);
    }

    /// <inheritdoc />
    public async Task<StorefrontOrderDetailResponse> GetDetailAsync(Guid userId, StorefrontOrderIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var order = await orderRepository
            .GetWhere(o => o.Id == request.Id && o.CompanyId == companyId && o.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment, tracking: false)
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.OrderNotFound;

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
            order.CouponCode);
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
}
