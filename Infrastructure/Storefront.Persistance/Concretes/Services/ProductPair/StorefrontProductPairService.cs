using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Catalog;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.ProductPair;

/// <inheritdoc />
public class StorefrontProductPairService(
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontProductPair> pairRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontReferenceRepository referenceRepository,
    ISubscriptionServiceGate subscriptionGate,
    IEnumerable<IStorefrontOrderHistoryReader> historyReaders,
    StorefrontLiveProductReader liveReader,
    IMemoryCache cache,
    ILogger<StorefrontProductPairService> logger) : IStorefrontProductPairService
{
    private const int HistoryDays = 90;
    private const int MaxOrders = 3000;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(7);

    private const int MaxSuggestions = 3;
    /// <summary>Siteden okunan en fazla aday; dizinde stoklu görünen ürün sitede tükenmiş olabilir.</summary>
    private const int MaxLiveReads = 6;
    private const int CandidateLimit = 40;
    /// <summary>Tek siparişte birlikte geçmek rastlantı olabilir.</summary>
    private const int MinOrderCount = 2;
    /// <summary>Ziyaretçi sepete ekleme cevabını beklerken okunur; site yavaşsa kart önerisiz gösterilir.</summary>
    private static readonly TimeSpan SuggestTimeout = TimeSpan.FromSeconds(3);
    /// <summary>Ürün sayfası her açılışta sorar; birlikte alınanlar haftada bir yenilenir.</summary>
    private static readonly TimeSpan HasSuggestionsCacheTime = TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default)
    {
        var stopped = (await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken)).ToList();
        var before = DateTime.UtcNow - RefreshInterval;
        return await widgetRepository
            .GetWhere(w => w.IsActive && w.IsProductPairingEnabled && (w.ProductPairsDate == null || w.ProductPairsDate < before)
                && !stopped.Contains(w.CompanyId), tracking: false)
            .OrderBy(w => w.ProductPairsDate)
            .Select(w => w.Id)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> RefreshAsync(Guid widgetId, CancellationToken cancellationToken = default)
    {
        var target = await widgetRepository.GetWhere(w => w.Id == widgetId, tracking: false)
            .Select(w => new { w.CompanyId, w.CompanyExtensionId })
            .FirstOrDefaultAsync(cancellationToken);
        if (target is null)
            return false;

        var code = await referenceRepository.GetExtensionCodeAsync(target.CompanyExtensionId, cancellationToken);
        if (historyReaders.FirstOrDefault(r => string.Equals(r.ProviderCode, code, StringComparison.OrdinalIgnoreCase)) is not { } reader)
            return false;

        var now = DateTime.UtcNow;
        var orders = await reader.GetOrderedProductsAsync(target.CompanyId, now.AddDays(-HistoryDays), MaxOrders, cancellationToken);
        var counts = StorefrontProductPairRules.Count(orders);

        // Siparişler dakikalarca okunabilir; ayar ekranında bu sırada değişen alanların üzerine yazılmasın diye widget sonradan okunur.
        var widget = await widgetRepository.GetWhere(w => w.Id == widgetId && w.CompanyExtensionId == target.CompanyExtensionId).FirstOrDefaultAsync(cancellationToken);
        if (widget is null)
            return false;

        var saved = await pairRepository.GetWhere(p => p.CompanyExtensionId == target.CompanyExtensionId).ToListAsync(cancellationToken);
        foreach (var pair in saved)
        {
            if (!counts.Remove((pair.ExternalProductId, pair.RelatedExternalProductId), out var count))
            {
                pairRepository.Remove(pair);
            }
            else if (pair.OrderCount != count)
            {
                pair.OrderCount = count;
                pair.UpdatedDate = now;
            }
        }

        await pairRepository.AddRangeAsync(counts.Select(c => new StorefrontProductPair
        {
            Id = Guid.NewGuid(),
            CompanyId = target.CompanyId,
            CompanyExtensionId = target.CompanyExtensionId,
            ExternalProductId = c.Key.ProductId,
            RelatedExternalProductId = c.Key.RelatedId,
            OrderCount = c.Value,
            CreatedDate = now,
            UpdatedDate = now,
        }));

        widget.ProductPairsDate = now;
        widget.ProductPairsOrderCount = orders.Count;
        await pairRepository.SaveChangesAsync();
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontProductCard>> SuggestAsync(
        StorefrontWidget widget, Guid sessionId, string productId, CancellationToken cancellationToken = default)
    {
        if (!widget.IsProductPairingEnabled || widget.ProductPairsDate is null)
            return [];

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SuggestTimeout);
        try
        {
            var candidates = await FindCandidatesAsync(widget, sessionId, productId.Trim(), timeout.Token);
            var (products, _) = await liveReader.ReadAsync(widget, candidates, timeout.Token).WaitAsync(timeout.Token);
            return candidates
                .Select(id => products.GetValueOrDefault(id) is { IsActive: true, IsInStock: true } product
                    ? StorefrontProductCards.Create(product, widget.AllowedDomains)
                    : null)
                .OfType<StorefrontProductCard>()
                .Take(MaxSuggestions)
                .ToList();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Ürün sepete eklendi; öneri bulunamaması ziyaretçiye hata göstermez.
            logger.LogWarning(ex, "Birlikte alınan ürünler okunamadı. Widget={WidgetId}, Product={ProductId}", widget.Id, productId);
            return [];
        }
    }

    /// <inheritdoc />
    public async Task<bool> HasSuggestionsAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken = default)
    {
        if (!widget.IsProductPairingEnabled || widget.ProductPairsDate is null || string.IsNullOrWhiteSpace(productId))
            return false;

        var key = $"storefront:product-pairs:any:{widget.CompanyExtensionId}:{widget.ProductPairsDate:O}:{productId.Trim()}";
        if (cache.TryGetValue(key, out bool hasAny))
            return hasAny;

        hasAny = (await FindCandidatesAsync(widget, Guid.Empty, productId.Trim(), cancellationToken)).Count > 0;
        cache.Set(key, hasAny, HasSuggestionsCacheTime);
        return hasAny;
    }

    /// <summary>Siteden okunacak ürün numaraları: önce bu ürünle, yetmezse kategorisindeki ürünlerle birlikte alınanlar.</summary>
    private async Task<IReadOnlyList<string>> FindCandidatesAsync(StorefrontWidget widget, Guid sessionId, string productId, CancellationToken cancellationToken)
    {
        var extensionId = widget.CompanyExtensionId;
        var catalog = productRepository.GetWhere(p => p.CompanyExtensionId == extensionId, tracking: false);
        var pairs = pairRepository.GetWhere(p => p.CompanyExtensionId == extensionId, tracking: false);
        var excluded = await cartRepository
            .GetWhere(c => c.SessionId == sessionId && c.StatusCode == StorefrontCodes.CartStatuses.Open, tracking: false)
            .SelectMany(c => c.Lines.Select(l => l.ExternalProductId))
            .ToListAsync(cancellationToken);
        excluded.Add(productId);
        var sellable = catalog
            .Where(p => p.IsActive && !excluded.Contains(p.ExternalProductId))
            .Where(StorefrontCatalogMapper.InStock(widget.CriticalStock));

        var category = await catalog.Where(p => p.ExternalProductId == productId).Select(p => p.Category).FirstOrDefaultAsync(cancellationToken);
        var direct = await pairs
            .Where(p => p.ExternalProductId == productId && p.OrderCount >= MinOrderCount)
            .Join(sellable, p => p.RelatedExternalProductId, c => c.ExternalProductId, (p, c) => new { c.ExternalProductId, c.Category, p.OrderCount })
            .OrderByDescending(c => c.OrderCount)
            .Take(CandidateLimit)
            .ToListAsync(cancellationToken);
        var ranked = StorefrontProductPairRules.Rank(category, direct.Select(c => new StorefrontPairCandidate(c.ExternalProductId, c.Category, c.OrderCount)));
        if (direct.Count >= MaxSuggestions || string.IsNullOrEmpty(category))
            return ranked.Take(MaxLiveReads).ToList();

        // Yeni ya da az satılan ürün: kategorisindeki ürünlerle en çok alınan, başka kategoriden ürünler.
        var sameCategory = catalog.Where(p => p.Category == category).Select(p => p.ExternalProductId);
        var related = await pairs
            .Where(p => sameCategory.Contains(p.ExternalProductId))
            .GroupBy(p => p.RelatedExternalProductId)
            .Select(g => new { ProductId = g.Key, OrderCount = g.Sum(p => p.OrderCount) })
            .Where(g => g.OrderCount >= MinOrderCount)
            .Join(sellable.Where(c => c.Category != category), g => g.ProductId, c => c.ExternalProductId, (g, c) => new { c.ExternalProductId, c.Category, g.OrderCount })
            .OrderByDescending(c => c.OrderCount)
            .Take(CandidateLimit)
            .ToListAsync(cancellationToken);
        return ranked
            .Concat(StorefrontProductPairRules.Rank(category, related.Select(c => new StorefrontPairCandidate(c.ExternalProductId, c.Category, c.OrderCount))))
            .Distinct(StringComparer.Ordinal)
            .Take(MaxLiveReads)
            .ToList();
    }
}
