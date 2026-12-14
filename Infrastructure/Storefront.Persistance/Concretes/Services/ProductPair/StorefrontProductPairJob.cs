using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.ProductPair;

/// <summary>
/// Birlikte alınan ürünlerin zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_PRODUCT_PAIRS). Mağaza başına haftada bir
/// hesaplanır; birinin hatası diğerlerini durdurmaz, sonraki çalışmada yeniden denenir.
/// </summary>
public sealed class StorefrontProductPairJob(
    IStorefrontProductPairService pairService,
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontProductPairJob> logger) : IScheduledJob
{
    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontProductPairs,
        "Birlikte alınan ürünler",
        "Sitenin son siparişlerinden birlikte alınan ürünleri haftada bir çıkarır; asistan sepete eklenen ürünün yanında onları önerir (dbo.StorefrontProductPairs).",
        IsEnabled: true,
        IntervalSeconds: 1800,
        MaxParallelism: null,
        LockTimeoutSeconds: 3600,
        []);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var refreshed = 0;
        foreach (var widgetId in await pairService.GetDueAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<IStorefrontProductPairService>().RefreshAsync(widgetId, cancellationToken))
                    refreshed++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Birlikte alınan ürünler çıkarılamadı, sonraki çalışmada yeniden denenecek: WidgetId={WidgetId}", widgetId);
            }
        }

        return refreshed;
    }
}
