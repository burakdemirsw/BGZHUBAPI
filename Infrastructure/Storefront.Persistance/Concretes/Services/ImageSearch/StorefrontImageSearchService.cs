using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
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
    IImageVectorStore vectorStore,
    IHttpClientFactory httpClientFactory) : IStorefrontImageSearchService
{
    /// <summary>
    /// Bu benzerliğin altındaki ürün fotoğraftakiyle ilgisiz sayılır. Ölçüm (FashionSigLIP, gerçek katalog): ürünle ilgisi
    /// olmayan fotoğraf en çok 0,57, ürünün kırpılmış / farklı açıdan fotoğrafı en az 0,75 benzerlik veriyor.
    /// </summary>
    private const float MinPhotoSimilarity = 0.65f;
    private const float MinProductSimilarity = 0.75f;

    /// <summary>Satıştan yeni kalkan ürünler elendikten sonra da yeterli sonuç kalsın diye fazladan okunan kayıt.</summary>
    private const int ExtraHits = 10;

    /// <summary>Taranmamış ürünün görseli en fazla bu sürede okunur; ziyaretçi cevabı beklerken okunur.</summary>
    private static readonly TimeSpan LiveImageTimeout = TimeSpan.FromSeconds(8);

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
        if (!IsEnabled || limit <= 0)
            return [];

        var productId = externalProductId.Trim();
        var collection = Collection(widget.CompanyExtensionId);
        // Stokta olmayanlar sonradan elendiği için geniş aranır.
        var count = (limit + ExtraHits) * 4;

        IReadOnlyList<ImageVectorHit> hits;
        if (await imageRepository.FindIndexedImageAsync(widget.CompanyExtensionId, productId, embeddingService.ModelVersion, cancellationToken) is { } imageId)
            hits = await vectorStore.SearchByPointAsync(collection, imageId, count, MinProductSimilarity, cancellationToken);
        else if (await ReadUnindexedVectorAsync(widget.CompanyExtensionId, productId, cancellationToken) is { } vector)
            hits = await vectorStore.SearchAsync(collection, vector, count, MinProductSimilarity, cancellationToken);
        else
            return [];

        return (await ToProductsAsync(widget, hits, cancellationToken))
            .Where(h => h.Product.IsInStock && h.Product.ProductId != productId)
            .Take(limit)
            .ToList();
    }

    /// <summary>
    /// Taranmamış ürünün ana görselinin vektörü. Stokta olmayan ürünün görseli taranmaz (Qdrant'ta yer tutmasın): benzeri en çok
    /// tükenen ürüne aranır, görseli o an okunup çevrilir, saklanmaz. Görseli yoksa null.
    /// </summary>
    private async Task<float[]?> ReadUnindexedVectorAsync(Guid companyExtensionId, string productId, CancellationToken cancellationToken)
    {
        if (await imageRepository.FindMainImageAsync(companyExtensionId, productId, cancellationToken) is not { } image)
            return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(LiveImageTimeout);
        var data = await StorefrontImageDownloader.DownloadAsync(
            httpClientFactory.CreateClient(StorefrontImageIndexService.HttpClientName), image, timeout.Token);
        return await embeddingService.GenerateEmbeddingFromBytesAsync(data, cancellationToken);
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
}
