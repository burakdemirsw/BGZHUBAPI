using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <inheritdoc />
public class StorefrontOrderCancellationPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontOrderCancellation> cancellationRepository) : IStorefrontOrderCancellationPanelService
{
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<StorefrontOrderCancellationListResponse> GetListAsync(
        Guid userId, StorefrontOrderCancellationListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);

        var searched = ApplySearch(
            ApplyPeriod(
                cancellationRepository.GetWhere(c => c.CompanyId == companyId, tracking: false),
                StorefrontPanelPeriod.Create(request.StartDate, request.EndDate)),
            StorefrontPanelSearch.Parse(request.Search));
        var counts = await searched
            .GroupBy(_ => 1)
            .Select(g => new { All = g.Count(), Requested = g.Count(c => c.IsRequest), Paid = g.Count(c => c.IsPaid) })
            .FirstOrDefaultAsync(cancellationToken);

        var query = ApplyStatus(searched, request);
        var total = await query
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Amount = g.Sum(c => c.OrderTotal) })
            .FirstOrDefaultAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(c => c.CreatedDate)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new StorefrontOrderCancellationListResponse(
            rows.Select(ToItem).ToList(),
            total?.Count ?? 0,
            total?.Amount ?? 0,
            counts is null
                ? new StorefrontOrderCancellationCountsResponse(0, 0, 0, 0)
                : new StorefrontOrderCancellationCountsResponse(counts.All, counts.All - counts.Requested, counts.Requested, counts.Paid));
    }

    private static StorefrontOrderCancellationListItemResponse ToItem(StorefrontOrderCancellation c) => new(
        c.Id,
        c.SessionId,
        StorefrontOrderCancellationStatuses.Of(c.IsRequest),
        c.OrderNumber,
        c.CustomerName,
        StorefrontConversationRules.VisitorPhone(c.Phone),
        c.ProductSummary,
        c.ItemCount,
        c.OrderTotal,
        c.PaymentMethodName,
        c.IsPaid,
        c.IsExported,
        c.OrderDate,
        c.CreatedDate);

    private static IQueryable<StorefrontOrderCancellation> ApplyPeriod(IQueryable<StorefrontOrderCancellation> query, StorefrontPanelPeriod period)
    {
        if (period.From is { } from)
            query = query.Where(c => c.CreatedDate >= from);
        if (period.To is { } to)
            query = query.Where(c => c.CreatedDate < to);
        return query;
    }

    private static IQueryable<StorefrontOrderCancellation> ApplyStatus(
        IQueryable<StorefrontOrderCancellation> query, StorefrontOrderCancellationListRequest request)
    {
        query = request.Status?.Trim().ToLowerInvariant() switch
        {
            StorefrontOrderCancellationStatuses.Cancelled => query.Where(c => !c.IsRequest),
            StorefrontOrderCancellationStatuses.Requested => query.Where(c => c.IsRequest),
            _ => query,
        };
        return request.IsPaidOnly ? query.Where(c => c.IsPaid) : query;
    }

    /// <summary>Sipariş no, müşteri adı, telefon ve ürün adında arar.</summary>
    private static IQueryable<StorefrontOrderCancellation> ApplySearch(IQueryable<StorefrontOrderCancellation> query, StorefrontPanelSearch? search)
    {
        if (search is null)
            return query;

        var term = search.Term;
        var hasDigits = search.Digits is not null;
        var digits = search.Digits ?? string.Empty;
        return query.Where(c =>
            c.OrderNumber.Contains(term)
            || (c.CustomerName != null && c.CustomerName.Contains(term))
            || (hasDigits && c.Phone.Contains(digits))
            || (c.ProductSummary != null && c.ProductSummary.Contains(term)));
    }
}
