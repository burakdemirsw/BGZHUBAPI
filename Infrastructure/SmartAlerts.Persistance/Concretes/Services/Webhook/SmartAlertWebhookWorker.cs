using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Sıradaki bildirimleri işler (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Birkaç bildirim aynı anda
/// işlenir; her bildirim kendi scope'unda çalışır, birinin hatası diğerlerini durdurmaz. Açılışta, API kapanırken yarım kalan ürün
/// listesi okumalarını yeniden sıraya alır.
/// </summary>
public sealed class SmartAlertWebhookWorker(
    IServiceScopeFactory scopeFactory,
    SmartAlertWebhookQueue queue,
    ILogger<SmartAlertWebhookWorker> logger) : BackgroundService
{
    private const int Parallelism = 4;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResumeProductSyncsAsync(stoppingToken);
        await Task.WhenAll(Enumerable.Range(0, Parallelism).Select(_ => ConsumeAsync(stoppingToken)));
    }

    private async Task ResumeProductSyncsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SmartAlertWebhookProcessor>().ResumeProductSyncsAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Akıllı Uyarılar: yarım kalan ürün listesi okumaları yeniden sıraya alınamadı.");
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var (notice, dueDate) in queue.ReadAllAsync(stoppingToken))
            {
                var wait = dueDate - DateTime.UtcNow;
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, stoppingToken);

                queue.Release(notice);
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<SmartAlertWebhookProcessor>().ProcessAsync(notice, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Akıllı Uyarılar: bildirim işlenemedi. CompanyId={CompanyId}, Kind={Kind}", notice.CompanyId, notice.Kind);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor
        }
    }
}
