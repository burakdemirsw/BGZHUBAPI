using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>
/// Sıradaki üye aramalarını yapar (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Her arama kendi
/// kapsamında çalışır, birinin hatası diğerlerini durdurmaz. Sitenin servisi yorulmasın diye aynı anda en çok
/// <see cref="MaxParallelLookups"/> arama yapılır.
/// </summary>
public sealed class StorefrontMemberLookupWorker(
    IServiceScopeFactory scopeFactory,
    StorefrontMemberLookupQueue queue,
    ILogger<StorefrontMemberLookupWorker> logger) : BackgroundService
{
    private const int MaxParallelLookups = 4;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = MaxParallelLookups, CancellationToken = stoppingToken };
            await Parallel.ForEachAsync(queue.ReadAllAsync(stoppingToken), options,
                async (lookup, cancellationToken) => await RecognizeAsync(lookup, cancellationToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor
        }
    }

    private async Task RecognizeAsync(StorefrontMemberLookup lookup, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IStorefrontMemberService>().RecognizeQueuedAsync(lookup, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront ziyaretçisi sırada aranamadı, sohbet üyesiz sürüyor: SessionId={SessionId}", lookup.SessionId);
        }
        finally
        {
            queue.Complete(lookup);
        }
    }
}
