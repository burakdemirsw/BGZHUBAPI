using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <inheritdoc />
public class StorefrontProductPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontCatalogService catalogService,
    IStorefrontImageIndexService imageIndexService) : IStorefrontProductPanelService
{
    private const int MaxPageSize = 100;
    /// <summary>Kategori / marka süzgecinde gönderilen en fazla seçenek.</summary>
    private const int MaxFilterOptions = 500;

    /// <inheritdoc />
    public async Task<StorefrontProductListResponse> GetListAsync(Guid userId, StorefrontProductListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .Select(w => new { w.CompanyExtensionId, w.AllowedDomains })
            .FirstOrDefaultAsync(cancellationToken);

        // Asistan henüz kurulmadı: ekran kuruluma yönlendirir.
        if (widget is null)
            return new StorefrontProductListResponse([], 0, new StorefrontProductCountsResponse(0, 0, 0, 0), null, [], []);

        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);
        var siteProducts = productRepository.GetWhere(
            p => p.CompanyId == companyId && p.CompanyExtensionId == widget.CompanyExtensionId, tracking: false);
        var status = await catalogService.GetStatusAsync(userId, cancellationToken);
        // Resimle arama sunucuda kapalıysa görseller taranmaz: ürünlerde durum gösterilmez, süzgeç yok sayılır.
        var hasImageSearch = status?.ImageIndex?.IsEnabled == true;

        var query = ApplyFilters(siteProducts, request);
        if (hasImageSearch && !string.IsNullOrWhiteSpace(request.ImageState))
            query = imageIndexService.WhereImageState(query, request.ImageState.Trim().ToLowerInvariant());
        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new StorefrontProductListItemResponse(
                p.Id,
                p.ExternalProductId,
                p.Name,
                p.Brand,
                p.Category,
                p.ProductUrl,
                p.ImageUrl,
                p.MinPrice,
                p.CurrencyCode,
                p.TotalStock,
                p.IsActive,
                p.LastSyncedDate))
            .ToListAsync(cancellationToken);
        // Satıştan kalkan ya da stokta olmayan ürünün görselleri taranmaz (taranmışların vektörü silinir); durumu gelmez.
        var scans = hasImageSearch
            ? await imageIndexService.GetProductScansAsync(
                widget.CompanyExtensionId, rows.Where(p => p.IsActive).Select(p => p.ExternalProductId).ToList(), cancellationToken)
            : null;
        // Dizinde adres siteye göredir ("/urun-adi-123"); panelde açılabilmesi için mağazanın alan adı eklenir.
        var items = rows
            .Select(p => p with
            {
                ProductUrl = StorefrontDomainRules.ResolveSiteUrl(p.ProductUrl, widget.AllowedDomains),
                ImageScan = p.IsActive ? scans?.GetValueOrDefault(p.ExternalProductId) : null,
            })
            .ToList();

        return new StorefrontProductListResponse(
            items,
            totalCount,
            await GetCountsAsync(siteProducts, cancellationToken),
            status,
            await GetOptionsAsync(siteProducts, p => p.Category, cancellationToken),
            await GetOptionsAsync(siteProducts, p => p.Brand, cancellationToken),
            hasImageSearch ? await imageIndexService.CountByImageStateAsync(siteProducts, cancellationToken) : null);
    }

    private static IQueryable<StorefrontCatalogProduct> ApplyFilters(IQueryable<StorefrontCatalogProduct> query, StorefrontProductListRequest request)
    {
        query = request.Stock?.Trim().ToLowerInvariant() switch
        {
            StorefrontProductStockFilters.InStock => query.Where(p => p.IsActive && p.TotalStock > 0),
            StorefrontProductStockFilters.OutOfStock => query.Where(p => p.IsActive && p.TotalStock <= 0),
            StorefrontProductStockFilters.Passive => query.Where(p => !p.IsActive),
            _ => query.Where(p => p.IsActive),
        };

        if (!string.IsNullOrWhiteSpace(request.Category))
            query = query.Where(p => p.Category == request.Category);
        if (!string.IsNullOrWhiteSpace(request.Brand))
            query = query.Where(p => p.Brand == request.Brand);

        // Sohbetteki aramayla aynı dönüşüm: "Gömlek", "GOMLEK" ve "gomlek" aynı ürünü bulur.
        // Sitedeki ürün numarası arama metninde yoktur, tam eşleşmeyle ayrıca aranır.
        foreach (var term in StorefrontSearchText.Terms(request.Search))
            query = query.Where(p => p.SearchText.Contains(term) || p.ExternalProductId == term);

        return query;
    }

    private static async Task<StorefrontProductCountsResponse> GetCountsAsync(IQueryable<StorefrontCatalogProduct> products, CancellationToken cancellationToken)
    {
        var groups = await products
            .GroupBy(p => new { p.IsActive, InStock = p.TotalStock > 0 })
            .Select(g => new { g.Key.IsActive, g.Key.InStock, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var inStock = groups.Where(g => g.IsActive && g.InStock).Sum(g => g.Count);
        var outOfStock = groups.Where(g => g.IsActive && !g.InStock).Sum(g => g.Count);
        var passive = groups.Where(g => !g.IsActive).Sum(g => g.Count);
        return new StorefrontProductCountsResponse(inStock + outOfStock, inStock, outOfStock, passive);
    }

    private static async Task<List<string>> GetOptionsAsync(
        IQueryable<StorefrontCatalogProduct> products, Expression<Func<StorefrontCatalogProduct, string?>> selector, CancellationToken cancellationToken)
        => await products
            .Where(p => p.IsActive)
            .Select(selector)
            .Where(value => value != null && value != "")
            .Select(value => value!)
            .Distinct()
            .OrderBy(value => value)
            .Take(MaxFilterOptions)
            .ToListAsync(cancellationToken);
}
