using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Catalog;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Combination;

/// <inheritdoc />
public class StorefrontCombinationService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IEnumerable<IStorefrontCombinationReader> readers,
    StorefrontLiveProductReader liveReader,
    IMemoryCache cache,
    ILogger<StorefrontCombinationService> logger) : IStorefrontCombinationService
{
    private const int MaxSuggestions = 3;
    /// <summary>Siteden okunan en fazla ürün; dizinde stoklu görünen ürün sitede tükenmiş olabilir.</summary>
    private const int MaxLiveReads = 6;
    /// <summary>Kombin tanımı seyrek değişir; asistan ve sepet aynı ürün için siteyi yeniden sormasın.</summary>
    private static readonly TimeSpan DefinitionCacheDuration = TimeSpan.FromMinutes(10);
    /// <summary>Ziyaretçi sepete ekleme cevabını beklerken okunur; site yavaşsa kart önerisiz gösterilir.</summary>
    private static readonly TimeSpan SuggestTimeout = TimeSpan.FromSeconds(3);

    /// <inheritdoc />
    public async Task<bool> IsEnabledAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
        => widget.IsCombinationEnabled && await FindReaderAsync(widget, cancellationToken) is not null;

    /// <inheritdoc />
    public async Task<StorefrontCombination> FindAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken = default)
    {
        var combined = await GetDefinitionAsync(widget, productId.Trim(), cancellationToken);
        var (products, error) = await ReadSellableAsync(widget, combined, cancellationToken);

        // Site okunamadıysa "kombindeki ürünler tükendi" denmez.
        if (products.Count == 0 && error is not null)
            ExceptionDispatchInfo.Throw(error);

        return new StorefrontCombination(combined.Count > 0, products);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontProductCard>> SuggestAsync(
        StorefrontWidget widget, Guid sessionId, string productId, CancellationToken cancellationToken = default)
    {
        if (!widget.IsCombinationEnabled)
            return [];

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SuggestTimeout);
        try
        {
            var combined = await GetDefinitionAsync(widget, productId.Trim(), timeout.Token);
            if (combined.Count == 0)
                return [];

            var inCart = await cartRepository
                .GetWhere(c => c.SessionId == sessionId && c.StatusCode == StorefrontCodes.CartStatuses.Open, tracking: false)
                .SelectMany(c => c.Lines.Select(l => l.ExternalProductId))
                .ToListAsync(timeout.Token);
            var (products, _) = await ReadSellableAsync(widget, combined.Except(inCart, StringComparer.Ordinal).ToList(), timeout.Token);
            return products
                .Select(product => StorefrontProductCards.Create(product, widget.AllowedDomains))
                .OfType<StorefrontProductCard>()
                .Take(MaxSuggestions)
                .ToList();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Ürün sepete eklendi; kombinin okunamaması ziyaretçiye hata göstermez.
            logger.LogWarning(ex, "Kombin ürünler okunamadı. Widget={WidgetId}, Product={ProductId}", widget.Id, productId);
            return [];
        }
    }

    /// <summary>Sitede tanımlı kombindeki ürün numaraları; kombin yoksa ya da platform desteklenmiyorsa boş.</summary>
    private async Task<IReadOnlyList<string>> GetDefinitionAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken)
    {
        var key = $"storefront-combination:{widget.CompanyExtensionId:N}:{productId}";
        if (cache.TryGetValue(key, out IReadOnlyList<string>? cached) && cached is not null)
            return cached;

        if (await FindReaderAsync(widget, cancellationToken) is not { } reader)
            return [];

        return await ReadAndCacheAsync().WaitAsync(cancellationToken);

        // Site servisi iptal edilemez: beklemekten vazgeçilse de okuma biter ve sonraki istek için saklanır.
        async Task<IReadOnlyList<string>> ReadAndCacheAsync()
            => cache.Set(key, await reader.GetCombinedProductsAsync(widget.CompanyId, productId, cancellationToken), DefinitionCacheDuration);
    }

    /// <summary>Dizinde stoklu görünenleri siteden canlı okur; sitede tükenmiş ya da satıştan kalkmış olan atlanır.</summary>
    private async Task<(IReadOnlyList<StorefrontCatalogProductModel> Products, Exception? Error)> ReadSellableAsync(
        StorefrontWidget widget, IReadOnlyList<string> productIds, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
            return ([], null);

        var sellable = await productRepository
            .GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.IsActive && productIds.Contains(p.ExternalProductId), tracking: false)
            .Where(StorefrontCatalogMapper.InStock(widget.CriticalStock))
            .Select(p => p.ExternalProductId)
            .ToListAsync(cancellationToken);
        var candidates = productIds.Where(id => sellable.Contains(id, StringComparer.Ordinal)).Take(MaxLiveReads).ToList();
        var (products, error) = await liveReader.ReadAsync(widget, candidates, cancellationToken).WaitAsync(cancellationToken);
        return (candidates.Select(id => products.GetValueOrDefault(id)).OfType<StorefrontCatalogProductModel>().Where(p => p.IsInStock).ToList(), error);
    }

    private async Task<IStorefrontCombinationReader?> FindReaderAsync(StorefrontWidget widget, CancellationToken cancellationToken)
        => await referenceRepository.GetExtensionCodeAsync(widget.CompanyExtensionId, cancellationToken) is { } code
            ? readers.FirstOrDefault(r => string.Equals(r.ProviderCode, code, StringComparison.OrdinalIgnoreCase))
            : null;
}
