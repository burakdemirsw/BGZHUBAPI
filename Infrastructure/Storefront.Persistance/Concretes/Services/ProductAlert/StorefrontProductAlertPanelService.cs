using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.ProductAlert;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Order;
using PanelStatuses = Storefront.Application.DTOs.ProductAlert.StorefrontProductAlertPanelStatuses;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.ProductAlertStatuses;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <inheritdoc />
public class StorefrontProductAlertPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontStockAlert> stockAlertRepository,
    IStorefrontRepository<StorefrontPriceAlert> priceAlertRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    StorefrontOrderPanelReader reader) : IStorefrontProductAlertPanelService
{
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<StorefrontProductAlertListResponse> GetListAsync(Guid userId, StorefrontProductAlertListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        return IsPrice(request.Type)
            ? await ReadListAsync(priceAlertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false), companyId, request, cancellationToken)
            : await ReadListAsync(stockAlertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false), companyId, request, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontProductAlertProductListResponse> GetProductsAsync(Guid userId, StorefrontProductAlertProductListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        if (IsPrice(request.Type))
            return await ReadProductsAsync(
                priceAlertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false), companyId, request, variants: null, cancellationToken);

        var stockAlerts = Waiting(ApplyFilters(
            stockAlertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false), request.Search, request.StartDate, request.EndDate));
        return await ReadProductsAsync(
            stockAlertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false), companyId, request, stockAlerts, cancellationToken);
    }

    private async Task<StorefrontProductAlertListResponse> ReadListAsync<TAlert>(
        IQueryable<TAlert> alerts, Guid companyId, StorefrontProductAlertListRequest request, CancellationToken cancellationToken)
        where TAlert : StorefrontProductAlert
    {
        var (page, pageSize) = Paging(request.Page, request.PageSize);
        var filtered = ApplyFilters(alerts, request.Search, request.StartDate, request.EndDate);

        var byStatus = await filtered
            .GroupBy(a => a.StatusCode)
            .Select(g => new { StatusCode = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.StatusCode, g => g.Count, cancellationToken);
        var counts = new StorefrontProductAlertCountsResponse(
            byStatus.Values.Sum(),
            byStatus.GetValueOrDefault(Statuses.Waiting) + byStatus.GetValueOrDefault(Statuses.Sending),
            byStatus.GetValueOrDefault(Statuses.Sent),
            byStatus.GetValueOrDefault(Statuses.Failed),
            byStatus.GetValueOrDefault(Statuses.Expired));

        var (query, totalCount) = request.Status?.Trim().ToLowerInvariant() switch
        {
            PanelStatuses.Waiting => (Waiting(filtered), counts.Waiting),
            PanelStatuses.Sent => (filtered.Where(a => a.StatusCode == Statuses.Sent), counts.Sent),
            PanelStatuses.Failed => (filtered.Where(a => a.StatusCode == Statuses.Failed), counts.Failed),
            PanelStatuses.Expired => (filtered.Where(a => a.StatusCode == Statuses.Expired), counts.Expired),
            _ => (filtered, counts.All),
        };

        var rows = await query
            .OrderByDescending(a => a.CreatedDate)
            .ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var names = await GetCustomerNamesAsync(rows.Select(a => a.SessionId), cancellationToken);
        var products = await GetCatalogAsync(companyId, rows.Select(a => a.ExternalProductId), cancellationToken);
        var items = rows
            .Select(a =>
            {
                var product = products.GetValueOrDefault((a.CompanyExtensionId, a.ExternalProductId));
                var price = a as StorefrontPriceAlert;
                return new StorefrontProductAlertListItemResponse(
                    a.Id,
                    a.SessionId,
                    a.ProductName,
                    product?.ProductUrl,
                    product?.ImageUrl,
                    (a as StorefrontStockAlert)?.VariantLabel,
                    price?.BasePrice,
                    price?.SentPrice,
                    price?.CurrencyCode,
                    names.GetValueOrDefault(a.SessionId),
                    "0" + a.Phone,
                    StatusName(a.StatusCode),
                    a.ErrorMessage,
                    a.CreatedDate,
                    a.SentDate,
                    a.ExpireDate);
            })
            .ToList();

        return new StorefrontProductAlertListResponse(items, totalCount, counts);
    }

    /// <summary>Haber beklenen ürünler. Seçenek dağılımı <paramref name="variants"/>'tan okunur; seçeneği olmayan türde null verilir.</summary>
    private async Task<StorefrontProductAlertProductListResponse> ReadProductsAsync<TAlert>(
        IQueryable<TAlert> alerts, Guid companyId, StorefrontProductAlertProductListRequest request, IQueryable<StorefrontStockAlert>? variants,
        CancellationToken cancellationToken)
        where TAlert : StorefrontProductAlert
    {
        var (page, pageSize) = Paging(request.Page, request.PageSize);
        var groups = Waiting(ApplyFilters(alerts, request.Search, request.StartDate, request.EndDate))
            .GroupBy(a => new { a.CompanyExtensionId, a.ExternalProductId });

        var totalCount = await groups.Select(g => g.Key).CountAsync(cancellationToken);
        var rows = await groups
            .Select(g => new
            {
                g.Key.CompanyExtensionId,
                g.Key.ExternalProductId,
                ProductName = g.Max(a => a.ProductName),
                PersonCount = g.Select(a => a.Phone).Distinct().Count(),
                FirstRequestDate = g.Min(a => a.CreatedDate),
                LastRequestDate = g.Max(a => a.CreatedDate),
            })
            .OrderByDescending(g => g.PersonCount)
            .ThenByDescending(g => g.LastRequestDate)
            .ThenBy(g => g.ExternalProductId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var productIds = rows.Select(r => r.ExternalProductId).ToList();
        var products = await GetCatalogAsync(companyId, productIds, cancellationToken);
        var variantCounts = await GetVariantCountsAsync(variants, productIds, cancellationToken);
        var items = rows
            .Select(r =>
            {
                var key = (r.CompanyExtensionId, r.ExternalProductId);
                var product = products.GetValueOrDefault(key);
                return new StorefrontProductAlertProductResponse(
                    r.ExternalProductId,
                    r.ProductName ?? string.Empty,
                    product?.ProductUrl,
                    product?.ImageUrl,
                    r.PersonCount,
                    variantCounts[key].OrderByDescending(v => v.PersonCount).ThenBy(v => v.Label).ToList(),
                    product?.TotalStock,
                    product?.MinPrice,
                    product?.CurrencyCode,
                    product?.IsActive,
                    r.FirstRequestDate,
                    r.LastRequestDate);
            })
            .ToList();

        return new StorefrontProductAlertProductListResponse(items, totalCount);
    }

    private static async Task<ILookup<(Guid, string), StorefrontProductAlertVariantResponse>> GetVariantCountsAsync(
        IQueryable<StorefrontStockAlert>? alerts, List<string> productIds, CancellationToken cancellationToken)
    {
        if (alerts is null || productIds.Count == 0)
            return Array.Empty<StorefrontProductAlertVariantResponse>().ToLookup(_ => (Guid.Empty, string.Empty));

        var rows = await alerts
            .Where(a => productIds.Contains(a.ExternalProductId))
            .GroupBy(a => new { a.CompanyExtensionId, a.ExternalProductId, a.VariantLabel })
            .Select(g => new
            {
                g.Key.CompanyExtensionId,
                g.Key.ExternalProductId,
                g.Key.VariantLabel,
                PersonCount = g.Select(a => a.Phone).Distinct().Count(),
            })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(
            r => (r.CompanyExtensionId, r.ExternalProductId),
            r => new StorefrontProductAlertVariantResponse(r.VariantLabel, r.PersonCount));
    }

    /// <summary>SMS'i o an gönderilen istek de henüz haber almamış sayılır.</summary>
    private static IQueryable<TAlert> Waiting<TAlert>(IQueryable<TAlert> query) where TAlert : StorefrontProductAlert
        => query.Where(a => a.StatusCode == Statuses.Waiting || a.StatusCode == Statuses.Sending);

    /// <summary>Ürün adı, telefon ve sohbetteki müşterinin adında arar; tarih isteğin bırakıldığı gündür.</summary>
    private IQueryable<TAlert> ApplyFilters<TAlert>(IQueryable<TAlert> query, string? searchText, DateTime? startDate, DateTime? endDate)
        where TAlert : StorefrontProductAlert
    {
        var period = StorefrontPanelPeriod.Create(startDate, endDate);
        if (period.From is { } from)
            query = query.Where(a => a.CreatedDate >= from);
        if (period.To is { } to)
            query = query.Where(a => a.CreatedDate < to);

        if (StorefrontPanelSearch.Parse(searchText) is not { } search)
            return query;

        var term = search.Term;
        var hasDigits = search.Digits is not null;
        var digits = search.Digits ?? string.Empty;
        var sessions = sessionRepository.GetAll(tracking: false);
        var customers = customerRepository.GetAll(tracking: false);
        return query.Where(a =>
            a.ProductName.Contains(term)
            || (hasDigits && a.Phone.Contains(digits))
            || sessions.Any(s => s.Id == a.SessionId
                && ((s.VisitorName != null && s.VisitorName.Contains(term))
                    || customers.Any(c => c.Id == s.CustomerId && (c.FirstName + " " + c.LastName).Contains(term)))));
    }

    /// <summary>Sohbet → müşterinin adı; sipariş bilgisi girilmediyse sohbet başında yazılan ad.</summary>
    private async Task<Dictionary<Guid, string?>> GetCustomerNamesAsync(IEnumerable<Guid> sessionIds, CancellationToken cancellationToken)
    {
        var ids = sessionIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        var sessions = await sessionRepository
            .GetWhere(s => ids.Contains(s.Id), tracking: false)
            .Select(s => new { s.Id, s.CustomerId, s.VisitorName })
            .ToListAsync(cancellationToken);
        var contacts = await reader.GetContactsAsync(sessions.Select(s => s.CustomerId).OfType<Guid>(), cancellationToken);
        return sessions.ToDictionary(
            s => s.Id,
            s => (s.CustomerId is { } customerId ? contacts.GetValueOrDefault(customerId)?.FullName : null) ?? s.VisitorName);
    }

    /// <summary>Ürünlerin dizindeki güncel bilgisi; adresler mağazanın alan adıyla tamamlanır.</summary>
    private async Task<Dictionary<(Guid, string), CatalogInfo>> GetCatalogAsync(
        Guid companyId, IEnumerable<string> productIds, CancellationToken cancellationToken)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        var products = await productRepository
            .GetWhere(p => p.CompanyId == companyId && ids.Contains(p.ExternalProductId), tracking: false)
            .Select(p => new { p.CompanyExtensionId, p.ExternalProductId, p.ProductUrl, p.ImageUrl, p.TotalStock, p.MinPrice, p.CurrencyCode, p.IsActive })
            .ToListAsync(cancellationToken);
        var domains = (await widgetRepository
                .GetWhere(w => w.CompanyId == companyId, tracking: false)
                .Select(w => new { w.CompanyExtensionId, w.AllowedDomains })
                .ToListAsync(cancellationToken))
            .ToLookup(w => w.CompanyExtensionId, w => w.AllowedDomains);

        return products
            .GroupBy(p => (p.CompanyExtensionId, p.ExternalProductId))
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var product = g.First();
                    var allowedDomains = domains[product.CompanyExtensionId].FirstOrDefault();
                    return new CatalogInfo(
                        StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, allowedDomains),
                        StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, allowedDomains),
                        product.TotalStock,
                        product.MinPrice,
                        product.CurrencyCode,
                        product.IsActive);
                });
    }

    private static bool IsPrice(string? type)
        => string.Equals(type?.Trim(), StorefrontProductAlertTypes.Price, StringComparison.OrdinalIgnoreCase);

    private static (int Page, int PageSize) Paging(int page, int pageSize) => (Math.Max(1, page), Math.Clamp(pageSize, 1, MaxPageSize));

    private static string StatusName(byte statusCode) => statusCode switch
    {
        Statuses.Sending => PanelStatuses.Sending,
        Statuses.Sent => PanelStatuses.Sent,
        Statuses.Failed => PanelStatuses.Failed,
        Statuses.Expired => PanelStatuses.Expired,
        _ => PanelStatuses.Waiting,
    };

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    private sealed record CatalogInfo(string? ProductUrl, string? ImageUrl, decimal TotalStock, decimal? MinPrice, string? CurrencyCode, bool IsActive);
}
