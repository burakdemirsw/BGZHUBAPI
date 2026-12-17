using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <summary>
/// Sohbetten gelen satışın zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_ORDER_MATCH): sitede verilen siparişi siteden okuyup
/// sohbetle karşılaştırır. Sipariş başına ayrı kapsam açılır; birinin hatası diğerlerini durdurmaz.
/// </summary>
public sealed class StorefrontOrderMatchJob(
    IStorefrontOrderMatchService matchService,
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontOrderMatchJob> logger) : IScheduledJob
{
    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontOrderMatch,
        "Sohbetten gelen satışlar",
        "Sitede verilen siparişi okuyup telefonu, üyesi ve ürünleriyle son 30 günün sohbetlerine bağlar (sıra: dbo.StorefrontOrderChecks).",
        IsEnabled: true,
        IntervalSeconds: 60,
        MaxParallelism: null,
        LockTimeoutSeconds: 900,
        []);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var matched = 0;
        foreach (var checkId in await matchService.GetDueAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<IStorefrontOrderMatchService>().CheckAsync(checkId, cancellationToken))
                    matched++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Sipariş sohbetlerle karşılaştırılamadı: CheckId={CheckId}", checkId);
            }
        }

        return matched;
    }
}
