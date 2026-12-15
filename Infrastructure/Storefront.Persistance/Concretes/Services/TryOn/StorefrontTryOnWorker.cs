using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.TryOn;

/// <summary>
/// Sıradaki tahmini görselleri hazırlar (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Her iş kendi kapsamında
/// çalışır, birinin hatası diğerlerini durdurmaz. Sağlayıcıya aynı anda en çok <see cref="MaxParallelJobs"/> istek gider.
/// </summary>
public sealed class StorefrontTryOnWorker(
    IServiceScopeFactory scopeFactory,
    StorefrontTryOnQueue queue,
    ILogger<StorefrontTryOnWorker> logger) : BackgroundService
{
    private const int MaxParallelJobs = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = MaxParallelJobs, CancellationToken = stoppingToken };
            await Parallel.ForEachAsync(queue.ReadAllAsync(stoppingToken), options,
                async (job, cancellationToken) => await ProcessAsync(job, cancellationToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor
        }
    }

    private async Task ProcessAsync(StorefrontTryOnJob job, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IStorefrontTryOnService>().ProcessAsync(job, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront tahmini görseli hazırlanamadı: ImageId={ImageId}, SessionId={SessionId}", job.ImageId, job.SessionId);
        }
    }
}
