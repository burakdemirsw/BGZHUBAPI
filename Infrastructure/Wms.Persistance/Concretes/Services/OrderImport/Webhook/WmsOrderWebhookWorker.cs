using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;

namespace Wms.Persistance.Concretes.Services.OrderImport.Webhook
{
    /// <summary>
    /// Sıradaki sipariş bildirimlerini aktarır (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Her bildirim
    /// kendi scope'unda, şirketin firma veritabanıyla çalışır; birinin hatası diğerlerini durdurmaz. Site API'sine aynı anda çok
    /// istek gitmesin diye az sayıda bildirim birlikte işlenir.
    /// </summary>
    public sealed class WmsOrderWebhookWorker(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsOrderWebhookQueue queue,
        ILogger<WmsOrderWebhookWorker> logger) : BackgroundService
    {
        private const int Parallelism = 2;

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
            => Task.WhenAll(Enumerable.Range(0, Parallelism).Select(_ => ConsumeAsync(stoppingToken)));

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
                        // Sıradayken firma veritabanı kapatılmış olabilir.
                        if (!companyDatabases.HasDatabase(notice.CompanyId))
                            continue;

                        await using var scope = scopeFactory.CreateAsyncScope();
                        scope.ServiceProvider.GetRequiredService<IWmsTenantScope>().Use(notice.CompanyId);
                        await scope.ServiceProvider.GetRequiredService<IWmsOrderSyncService>().ImportFromWebhookAsync(
                            new WmsWebhookOrderRequest(notice.CompanyId, notice.CompanyExtensionId, notice.ProviderCode, notice.OrderKey),
                            stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "WMS: bildirimi gelen sipariş aktarılamadı. CompanyId={CompanyId}, Provider={Provider}, OrderKey={OrderKey}",
                            notice.CompanyId, notice.ProviderCode, notice.OrderKey);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Uygulama kapanıyor
            }
        }
    }
}
