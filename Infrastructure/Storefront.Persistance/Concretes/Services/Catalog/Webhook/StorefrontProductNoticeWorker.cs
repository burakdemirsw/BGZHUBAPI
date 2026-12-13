using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Catalog.Webhook;

/// <summary>
/// Sıradaki ürün bildirimlerini işler (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Ürünler sırayla
/// okunur ki sitenin servisi yorulmasın; her ürün kendi kapsamında yazılır, birinin hatası diğerlerini durdurmaz. Yenilenen
/// ürünü bekleyen ziyaretçilere "gelince haber ver" SMS'i buradan hemen gider; dakikada bir, bildirim göndermeyen sitelerin
/// haberleri ve hata alan SMS'ler de tamamlanır.
/// </summary>
public sealed class StorefrontProductNoticeWorker(
    IServiceScopeFactory scopeFactory,
    StorefrontProductNoticeQueue queue,
    ILogger<StorefrontProductNoticeWorker> logger) : BackgroundService
{
    private const int BatchSize = 25;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DueAlertInterval = TimeSpan.FromMinutes(1);

    private DateTime _nextDueAlertCheck = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var timer = new PeriodicTimer(PollInterval);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                foreach (var target in queue.TakeFullScans(DateTime.UtcNow))
                    await RequestFullScanAsync(target, stoppingToken);

                foreach (var work in queue.TakeDue(DateTime.UtcNow, BatchSize))
                    await RefreshAsync(work, stoppingToken);

                if (DateTime.UtcNow < _nextDueAlertCheck)
                    continue;

                await SendDueStockAlertsAsync(stoppingToken);
                _nextDueAlertCheck = DateTime.UtcNow + DueAlertInterval;
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor
        }
    }

    private async Task RefreshAsync(StorefrontProductNoticeWork work, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IStorefrontCatalogUpdateService>().RefreshProductAsync(work.Notice, stoppingToken);
            if (result.UpdatedProductId is { } productId)
                await SendStockAlertsAsync(work.Notice.Target, productId, stoppingToken);
            if (result.IsDone)
                return;

            var willRetry = queue.Retry(work, DateTime.UtcNow);
            logger.LogInformation("Bildirilen ürün sitede bulunamadı. Extension={ExtensionId}, {Kind}={Value}, WillRetry={WillRetry}",
                work.Notice.Target.CompanyExtensionId, work.Notice.Lookup.Kind, work.Notice.Lookup.Value, willRetry);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            var willRetry = queue.Retry(work, DateTime.UtcNow);
            logger.LogWarning(ex, "Ürün bildirimi işlenemedi. Extension={ExtensionId}, {Kind}={Value}, WillRetry={WillRetry}",
                work.Notice.Target.CompanyExtensionId, work.Notice.Lookup.Kind, work.Notice.Lookup.Value, willRetry);
        }
    }

    /// <summary>Haber gönderilemezse ürün yeniden okunmaz; bekleyen kaydı <see cref="SendDueStockAlertsAsync"/> tamamlar.</summary>
    private async Task SendStockAlertsAsync(StorefrontCatalogTarget target, string productId, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IStorefrontStockAlertSender>()
                .SendForProductAsync(target.CompanyExtensionId, productId, stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Ürün bildiriminden sonra stok haberi gönderilemedi. Extension={ExtensionId}, Product={ProductId}",
                target.CompanyExtensionId, productId);
        }
    }

    private async Task SendDueStockAlertsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IStorefrontStockAlertSender>().SendDueAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Bekleyen stok haberleri tamamlanamadı.");
        }
    }

    private async Task RequestFullScanAsync(StorefrontCatalogTarget target, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IStorefrontCatalogUpdateService>().RequestFullScanAsync(target, stoppingToken);
            logger.LogInformation("Çok sayıda ürün bildirimi geldi, tam tarama istendi. Extension={ExtensionId}", target.CompanyExtensionId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            queue.RetryFullScan(target);
            logger.LogWarning(ex, "Tam tarama istenemedi. Extension={ExtensionId}", target.CompanyExtensionId);
        }
    }
}
