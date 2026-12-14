using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>Önerilecek ürünleri siteden aynı anda okur. Okunamayan ürün atlanır; ilk hata da döner.</summary>
public class StorefrontLiveProductReader(IServiceScopeFactory scopeFactory, ILogger<StorefrontLiveProductReader> logger)
{
    private const int Parallelism = 4;

    public async Task<(IReadOnlyDictionary<string, StorefrontCatalogProductModel?> Products, Exception? Error)> ReadAsync(
        StorefrontWidget widget, IEnumerable<string> productIds, CancellationToken cancellationToken)
    {
        var products = new ConcurrentDictionary<string, StorefrontCatalogProductModel?>(StringComparer.Ordinal);
        var errors = new ConcurrentQueue<Exception>();

        await Parallel.ForEachAsync(
            productIds,
            new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = cancellationToken },
            async (productId, token) =>
            {
                try
                {
                    products[productId] = await ReadAsync(widget, productId, token);
                }
                catch (Exception ex) when (!token.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Önerilecek ürün siteden okunamadı. Widget={WidgetId}, Product={ProductId}", widget.Id, productId);
                    errors.Enqueue(ex);
                }
            });

        return (products, errors.TryPeek(out var error) ? error : null);
    }

    /// <summary>Site okuması veritabanını da kullanır; aynı anda birden çok ürün okunabilsin diye her okuma kendi kapsamındadır.</summary>
    public async Task<StorefrontCatalogProductModel?> ReadAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IStorefrontProductService>().GetProductAsync(widget, productId, cancellationToken);
    }
}
