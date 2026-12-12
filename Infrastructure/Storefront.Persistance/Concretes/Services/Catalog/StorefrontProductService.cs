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
    public async Task<IReadOnlyList<StorefrontCatalogSearchHit>> SearchAsync(Guid companyExtensionId, string query, int limit, CancellationToken cancellationToken = default)
    {
        var terms = StorefrontSearchText.Terms(query);
        if (terms.Count == 0 || limit <= 0)
            return [];

        var active = productRepository.GetWhere(p => p.CompanyExtensionId == companyExtensionId && p.IsActive, tracking: false);

        // 1) Bütün kelimeleri taşıyan ürünler; stokta olan önce.
        var allTerms = active;
        foreach (var term in terms)
            allTerms = allTerms.Where(p => p.SearchText.Contains(term));

        var exact = await allTerms
            .OrderByDescending(p => p.TotalStock > 0)
            .ThenBy(p => p.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);
        if (exact.Count > 0)
            return exact.Select(ToHit).ToList();

        // 2) Kelime köklerinden en az biriyle eşleşenler; en çok kelime tutan önce.
        var stems = terms.Select(StorefrontSearchText.Stem).Distinct().ToList();
        var candidates = await active
            .Where(p => stems.Any(s => p.SearchText.Contains(s)))
            .OrderByDescending(p => p.TotalStock > 0)
            .Take(FallbackCandidateLimit)
            .ToListAsync(cancellationToken);

        return candidates
            .Select(p => new { Product = p, Score = stems.Count(s => p.SearchText.Contains(s, StringComparison.Ordinal)) })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Product.TotalStock > 0)
            .ThenBy(x => x.Product.Name)
            .Take(limit)
            .Select(x => ToHit(x.Product))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> GetProductAsync(Guid companyId, Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(externalProductId))
            return null;

        var code = await referenceRepository.GetExtensionCodeAsync(companyExtensionId, cancellationToken)
            ?? throw StorefrontErrors.CatalogProviderNotSupported("?");
        var provider = providers.FirstOrDefault(p => string.Equals(p.ProviderCode, code, StringComparison.OrdinalIgnoreCase))
            ?? throw StorefrontErrors.CatalogProviderNotSupported(code);

        return await provider.GetProductAsync(companyId, externalProductId.Trim(), cancellationToken);
    }

    private static StorefrontCatalogSearchHit ToHit(StorefrontCatalogProduct p)
        => new(p.ExternalProductId, p.Name, p.Brand, p.Category, p.MinPrice, p.CurrencyCode, p.TotalStock > 0);
}
