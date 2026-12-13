using System;
using System.Collections.Generic;
using System.Linq;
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
public class StorefrontProductService(
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontReferenceRepository referenceRepository,
    IEnumerable<IStorefrontCatalogProvider> providers) : IStorefrontProductService
{
    /// <summary>Kelimelerden biriyle eşleşme aramasında puanlanmak üzere okunan en fazla satır.</summary>
    private const int FallbackCandidateLimit = 200;

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontCatalogSearchHit>> SearchAsync(StorefrontWidget widget, string query, int limit, CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
            return [];

        var companyExtensionId = widget.CompanyExtensionId;
        var criticalStock = widget.CriticalStock;
        var active = productRepository.GetWhere(p => p.CompanyExtensionId == companyExtensionId && p.IsActive, tracking: false);

        // Ürün linki ya da sitedeki ürün numarası ürünü doğrudan bulur; link yanılmaz, numara başka ürünün stok kodu da
        // olabileceği için o ürünler de arkasından eklenir.
        var reference = StorefrontProductReference.Parse(query);
        if (await FindReferencedAsync(active, reference, cancellationToken) is { } referenced)
        {
            var sameCode = reference.IsLink || limit == 1
                ? []
                : await FindByCodeAsync(active, reference.ProductNumber!, referenced.Id, criticalStock, limit - 1, cancellationToken);
            return sameCode.Prepend(referenced).Select(p => StorefrontCatalogMapper.ToHit(p, criticalStock)).ToList();
        }

        var terms = StorefrontSearchText.Terms(reference.SearchText);
        if (terms.Count == 0)
            return [];

        // 1) Bütün kelimeleri taşıyan ürünler; stokta olan önce.
        var allTerms = active;
        foreach (var term in terms)
            allTerms = allTerms.Where(p => p.SearchText.Contains(term));

        var exact = await allTerms
            .OrderByDescending(StorefrontCatalogMapper.InStock(criticalStock))
            .ThenBy(p => p.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);
        if (exact.Count > 0)
            return exact.Select(p => StorefrontCatalogMapper.ToHit(p, criticalStock)).ToList();

        // 2) Kelime köklerinden en az biriyle eşleşenler; en çok kelime tutan önce.
        var stems = terms.Select(StorefrontSearchText.Stem).Distinct().ToList();
        var candidates = await active
            .Where(p => stems.Any(s => p.SearchText.Contains(s)))
            .OrderByDescending(StorefrontCatalogMapper.InStock(criticalStock))
            .Take(FallbackCandidateLimit)
            .ToListAsync(cancellationToken);

        return candidates
            .Select(p => new { Product = p, Score = stems.Count(s => p.SearchText.Contains(s, StringComparison.Ordinal)) })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => StorefrontCatalogMapper.IsInStock(x.Product, criticalStock))
            .ThenBy(x => x.Product.Name)
            .Take(limit)
            .Select(x => StorefrontCatalogMapper.ToHit(x.Product, criticalStock))
            .ToList();
    }

    /// <summary>
    /// Linkteki ya da numarası verilen ürün; yoksa null. Linkteki numara, ürünün adresi sonradan değişmişse kullanılır ve
    /// başka sitenin linki yanlış ürüne gitmesin diye linkteki ad ile ürünün en az bir kelimesi tutmalıdır.
    /// </summary>
    private static async Task<StorefrontCatalogProduct?> FindReferencedAsync(
        IQueryable<StorefrontCatalogProduct> active, StorefrontProductReference reference, CancellationToken cancellationToken)
    {
        if (reference.LinkPath is { } path
            && await active.FirstOrDefaultAsync(p => p.ProductUrl == path, cancellationToken) is { } byPath)
            return byPath;

        if (reference.ProductNumber is not { } number)
            return null;

        var product = await active.FirstOrDefaultAsync(p => p.ExternalProductId == number, cancellationToken);
        if (product is null || !reference.IsLink)
            return product;

        return StorefrontSearchText.Terms(reference.SearchText).Any(t => product.SearchText.Contains(t, StringComparison.Ordinal))
            ? product
            : null;
    }

    /// <summary>Stok kodunda ya da barkodunda numara tam kelime olarak geçen diğer ürünler ("EH 7503").</summary>
    private static Task<List<StorefrontCatalogProduct>> FindByCodeAsync(
        IQueryable<StorefrontCatalogProduct> active, string code, Guid exceptId, int criticalStock, int limit, CancellationToken cancellationToken)
    {
        var word = $" {code} ";
        return active
            .Where(p => p.Id != exceptId && (" " + p.SearchText + " ").Contains(word))
            .OrderByDescending(StorefrontCatalogMapper.InStock(criticalStock))
            .ThenBy(p => p.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductSummary?> FindSummaryAsync(Guid companyExtensionId, string? externalProductId, CancellationToken cancellationToken = default)
    {
        var productId = externalProductId?.Trim();
        if (string.IsNullOrEmpty(productId))
            return null;

        return await productRepository
            .GetWhere(p => p.CompanyExtensionId == companyExtensionId && p.ExternalProductId == productId, tracking: false)
            .Select(p => new StorefrontCatalogProductSummary(p.ExternalProductId, p.Name, p.ProductUrl, p.ImageUrl))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductSummary?> FindByPagePathAsync(Guid companyExtensionId, string? pagePath, CancellationToken cancellationToken = default)
    {
        if (StorefrontProductReference.ParsePagePath(pagePath) is not { } path || path == StorefrontProductReference.HomePath)
            return null;

        // Aynı ürün sitede bir ön ekle de açılabilir ("/en/saten-elbise-17719"); tam eşleşen adres önce gelir.
        var lastSegment = path[path.LastIndexOf('/')..];
        return await productRepository
            .GetWhere(p => p.CompanyExtensionId == companyExtensionId && p.IsActive
                && p.ProductUrl != null && (p.ProductUrl == path || p.ProductUrl.EndsWith(lastSegment)), tracking: false)
            .OrderByDescending(p => p.ProductUrl == path)
            .Select(p => new StorefrontCatalogProductSummary(p.ExternalProductId, p.Name, p.ProductUrl, p.ImageUrl))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> GetProductAsync(StorefrontWidget widget, string externalProductId, CancellationToken cancellationToken = default)
        => (await GetSiteProductAsync(widget, externalProductId, cancellationToken))?.WithCriticalStock(widget.CriticalStock);

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> GetSiteProductAsync(StorefrontWidget widget, string externalProductId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(externalProductId))
            return null;

        var code = await referenceRepository.GetExtensionCodeAsync(widget.CompanyExtensionId, cancellationToken)
            ?? throw StorefrontErrors.CatalogProviderNotSupported("?");
        var provider = providers.FirstOrDefault(p => string.Equals(p.ProviderCode, code, StringComparison.OrdinalIgnoreCase))
            ?? throw StorefrontErrors.CatalogProviderNotSupported(code);

        return await provider.GetProductAsync(widget.CompanyId, externalProductId.Trim(), cancellationToken);
    }
}
