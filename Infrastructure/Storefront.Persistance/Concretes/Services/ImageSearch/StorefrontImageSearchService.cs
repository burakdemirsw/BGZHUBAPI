using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.ImageSearch;

/// <inheritdoc />
public class StorefrontImageSearchService(
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontCatalogImageRepository imageRepository,
    IEmbeddingService embeddingService,
    IImageVectorStore vectorStore) : IStorefrontImageSearchService
{
    /// <summary>
    /// Bu benzerliğin altındaki ürün fotoğraftakiyle ilgisiz sayılır. Ölçüm (FashionSigLIP, gerçek katalog): ürünle ilgisi
    /// olmayan fotoğraf en çok 0,57, ürünün kırpılmış / farklı açıdan fotoğrafı en az 0,75 benzerlik veriyor.
    /// </summary>
    private const float MinPhotoSimilarity = 0.65f;
    private const float MinProductSimilarity = 0.75f;

    /// <summary>Satıştan yeni kalkan ürünler elendikten sonra da yeterli sonuç kalsın diye fazladan okunan kayıt.</summary>
    private const int ExtraHits = 10;

    /// <inheritdoc />
    public bool IsEnabled => vectorStore.IsConfigured && embeddingService.IsAvailable;

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontImageSearchHit>> SearchByPhotoAsync(StorefrontWidget widget, byte[] photo, int limit, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled || limit <= 0)
            return [];

        var vector = await embeddingService.GenerateEmbeddingFromBytesAsync(photo, cancellationToken);
        var hits = await vectorStore.SearchAsync(Collection(widget.CompanyExtensionId), vector, limit + ExtraHits, MinPhotoSimilarity, cancellationToken);
        return (await ToProductsAsync(widget, hits, cancellationToken)).Take(limit).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontImageSearchHit>> FindSimilarAsync(StorefrontWidget widget, string externalProductId, int limit, CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
            return [];

        var productId = externalProductId.Trim();
        if (IsEnabled && await imageRepository.FindIndexedImageAsync(widget.CompanyExtensionId, productId, embeddingService.ModelVersion, cancellationToken) is { } imageId)
        {
            // Stokta olmayanlar sonradan elendiği için geniş aranır.
            var hits = await vectorStore.SearchByPointAsync(Collection(widget.CompanyExtensionId), imageId, (limit + ExtraHits) * 4, MinProductSimilarity, cancellationToken);
            var similar = (await ToProductsAsync(widget, hits, cancellationToken))
                .Where(h => h.Product.IsInStock && h.Product.ProductId != productId)
                .Take(limit)
                .ToList();
            if (similar.Count > 0)
                return similar;
        }

        return await FindInCategoryAsync(widget, productId, limit, cancellationToken);
    }

    private string Collection(Guid companyExtensionId) => StorefrontImageRules.CollectionName(companyExtensionId, embeddingService.ModelVersion);

    private IQueryable<StorefrontCatalogProduct> ActiveProducts(Guid companyExtensionId)
        => productRepository.GetWhere(p => p.CompanyExtensionId == companyExtensionId && p.IsActive, tracking: false);

    /// <summary>Vektör sonuçlarını satıştaki ürünlere çevirir; sıra (en benzer önce) korunur.</summary>
    private async Task<IEnumerable<StorefrontImageSearchHit>> ToProductsAsync(StorefrontWidget widget, IReadOnlyList<ImageVectorHit> hits, CancellationToken cancellationToken)
    {
        if (hits.Count == 0)
            return [];

        var ids = hits.Select(h => h.ItemId).ToList();
        var products = await ActiveProducts(widget.CompanyExtensionId)
            .Where(p => ids.Contains(p.ExternalProductId))
            .ToDictionaryAsync(p => p.ExternalProductId, cancellationToken);

        return hits
            .Where(h => products.ContainsKey(h.ItemId))
            .Select(h => new StorefrontImageSearchHit(StorefrontCatalogMapper.ToHit(products[h.ItemId], widget.CriticalStock), h.Score));
    }

    /// <summary>Aynı kategoriden, fiyatı en yakın stoktaki ürünler.</summary>
    private async Task<IReadOnlyList<StorefrontImageSearchHit>> FindInCategoryAsync(StorefrontWidget widget, string productId, int limit, CancellationToken cancellationToken)
    {
        var active = ActiveProducts(widget.CompanyExtensionId);
        var source = await active.FirstOrDefaultAsync(p => p.ExternalProductId == productId, cancellationToken);
        if (source?.Category is null)
            return [];

        var price = source.MinPrice ?? 0;
        var products = await active
            .Where(p => p.Category == source.Category && p.Id != source.Id)
            .Where(StorefrontCatalogMapper.InStock(widget.CriticalStock))
            .OrderBy(p => Math.Abs((p.MinPrice ?? 0) - price))
            .Take(limit)
            .ToListAsync(cancellationToken);
        return products.Select(p => new StorefrontImageSearchHit(StorefrontCatalogMapper.ToHit(p, widget.CriticalStock), 0)).ToList();
    }
}
