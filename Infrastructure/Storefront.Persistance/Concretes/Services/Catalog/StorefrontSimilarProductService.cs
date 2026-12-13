using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Adaylar dizinden puanlanır (<see cref="StorefrontSimilarityRules"/>), en iyileri siteden canlı okunup bedene ve stoğa göre
/// elenir: dizinde yalnız ürünün toplam stoğu vardır, hangi bedenin kaldığı siteden öğrenilir.
/// </summary>
public class StorefrontSimilarProductService(
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontImageSearchService imageSearchService,
    IServiceScopeFactory scopeFactory,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontSimilarProductService> logger) : IStorefrontSimilarProductService
{
    /// <summary>Kategoriden adına bakılacak en fazla ürün (fiyatı en yakın olanlar).</summary>
    private const int CategoryCandidateLimit = 500;
    private const int VisualCandidateLimit = 40;

    /// <summary>Bir istekte siteden okunan en fazla aday; ziyaretçi cevabı beklerken okunur.</summary>
    private const int MaxLiveReads = 24;
    private const int LiveReadParallelism = 4;

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontSimilarProduct>> FindAsync(StorefrontWidget widget, StorefrontSimilarProductQuery query, CancellationToken cancellationToken = default)
    {
        var productId = query.ProductId.Trim();
        var source = await productRepository
            .GetWhere(p => p.CompanyExtensionId == widget.CompanyExtensionId && p.ExternalProductId == productId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        if (source is null)
            return [];

        var size = NullIfEmpty(query.Size);
        var color = NullIfEmpty(query.Color) ?? await FindColorAsync(widget, productId, cancellationToken);
        var candidates = await FindCandidatesAsync(widget, source, color, cancellationToken);

        var found = new List<(StorefrontSimilarProduct Item, double Score)>();
        Exception? readError = null;
        foreach (var batch in candidates.Take(MaxLiveReads).Chunk(Math.Max(_options.SearchResultLimit, 1)))
        {
            var (products, error) = await ReadLiveAsync(widget, batch, cancellationToken);
            readError ??= error;

            foreach (var candidate in batch)
            {
                if (products.GetValueOrDefault(candidate.ProductId) is { } product && Select(product, size, color) is { } item)
                    found.Add((item, candidate.Score(item.MatchesColor == true)));
            }

            if (found.Count >= _options.MaxProductCards)
                break;
        }

        // Site okunamadıysa "benzer ürün yok" denmez.
        if (found.Count == 0 && readError is not null)
            ExceptionDispatchInfo.Throw(readError);

        return found.OrderByDescending(f => f.Score).Select(f => f.Item).ToList();
    }

    /// <summary>Görünüşü benzeyenler ile aynı kategorideki stoklu ürünler, en yüksek puan önce.</summary>
    private async Task<List<Candidate>> FindCandidatesAsync(StorefrontWidget widget, StorefrontCatalogProduct source, string? color, CancellationToken cancellationToken)
    {
        var active = productRepository.GetWhere(
            p => p.CompanyExtensionId == widget.CompanyExtensionId && p.IsActive && p.Id != source.Id, tracking: false);
        var price = source.MinPrice ?? 0;

        var similarities = await FindVisualAsync(widget, source.ExternalProductId, cancellationToken);
        var visualIds = similarities.Keys.ToList();
        var rows = visualIds.Count == 0
            ? []
            : await active.Where(p => visualIds.Contains(p.ExternalProductId)).ToListAsync(cancellationToken);
        if (source.Category is { } category)
        {
            rows.AddRange(await active
                .Where(p => p.Category == category)
                .Where(StorefrontCatalogMapper.InStock(widget.CriticalStock))
                .OrderBy(p => Math.Abs((p.MinPrice ?? 0) - price))
                .Take(CategoryCandidateLimit)
                .ToListAsync(cancellationToken));
        }

        return rows
            .DistinctBy(p => p.ExternalProductId)
            .Select(p => (
                Candidate: new Candidate(
                    p.ExternalProductId,
                    similarities.TryGetValue(p.ExternalProductId, out var similarity) ? similarity : null,
                    StorefrontSimilarityRules.NameSimilarity(source.Name, p.Name)),
                MatchesColor: color is not null && StorefrontSimilarityRules.MatchesColor(p.SearchText, color),
                PriceGap: Math.Abs((p.MinPrice ?? 0) - price)))
            .OrderByDescending(c => c.Candidate.Score(c.MatchesColor))
            .ThenBy(c => c.PriceGap)
            .Select(c => c.Candidate)
            .ToList();
    }

    /// <summary>Görünüşü benzeyen ürünlerin benzerliği. Görsel arama hata verirse ada göre önerilir.</summary>
    private async Task<Dictionary<string, double>> FindVisualAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken)
    {
        try
        {
            var hits = await imageSearchService.FindSimilarAsync(widget, productId, VisualCandidateLimit, cancellationToken);
            return hits.ToDictionary(h => h.Product.ProductId, h => (double)h.Similarity, StringComparer.Ordinal);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Benzer ürün görselden aranamadı. Widget={WidgetId}, Product={ProductId}", widget.Id, productId);
            return [];
        }
    }

    /// <summary>Ürünün kendi rengi. Okunamazsa renk aranmadan önerilir.</summary>
    private async Task<string?> FindColorAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken)
    {
        try
        {
            var product = await ReadProductAsync(widget, productId, cancellationToken);
            return product is null ? null : StorefrontSimilarityRules.SingleColor(product.ActiveVariants.Select(v => v.Label));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Benzeri aranan ürün siteden okunamadı. Widget={WidgetId}, Product={ProductId}", widget.Id, productId);
            return null;
        }
    }

    /// <summary>Stoktaki uygun seçenekleriyle ürün; istenen beden kalmadıysa null.</summary>
    private static StorefrontSimilarProduct? Select(StorefrontCatalogProductModel product, string? size, string? color)
    {
        if (!product.IsActive)
            return null;

        var variants = product.Variants
            .Where(v => v.IsAvailable && (size is null || StorefrontSimilarityRules.HasSize(v.Label, size)))
            .ToList();
        return variants.Count == 0
            ? null
            : new StorefrontSimilarProduct(
                product, variants, color is null ? null : variants.Any(v => StorefrontSimilarityRules.MatchesColor(v.Label, color)));
    }

    /// <summary>Okunamayan ürün atlanır; ilk hata da döner.</summary>
    private async Task<(IReadOnlyDictionary<string, StorefrontCatalogProductModel?> Products, Exception? Error)> ReadLiveAsync(
        StorefrontWidget widget, IReadOnlyList<Candidate> candidates, CancellationToken cancellationToken)
    {
        var products = new ConcurrentDictionary<string, StorefrontCatalogProductModel?>(StringComparer.Ordinal);
        var errors = new ConcurrentQueue<Exception>();

        await Parallel.ForEachAsync(
            candidates,
            new ParallelOptions { MaxDegreeOfParallelism = LiveReadParallelism, CancellationToken = cancellationToken },
            async (candidate, token) =>
            {
                try
                {
                    products[candidate.ProductId] = await ReadProductAsync(widget, candidate.ProductId, token);
                }
                catch (Exception ex) when (!token.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Benzer ürün siteden okunamadı. Widget={WidgetId}, Product={ProductId}", widget.Id, candidate.ProductId);
                    errors.Enqueue(ex);
                }
            });

        return (products, errors.TryPeek(out var error) ? error : null);
    }

    /// <summary>Site okuması veritabanını da kullanır; aynı anda birden çok ürün okunabilsin diye her okuma kendi kapsamındadır.</summary>
    private async Task<StorefrontCatalogProductModel?> ReadProductAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IStorefrontProductService>().GetProductAsync(widget, productId, cancellationToken);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Puanlanan aday. VisualSimilarity yalnız görünüşü benzeyen üründe doludur.</summary>
    private sealed record Candidate(string ProductId, double? VisualSimilarity, double NameSimilarity)
    {
        public double Score(bool matchesColor) => StorefrontSimilarityRules.Score(VisualSimilarity, NameSimilarity, matchesColor);
    }
}
