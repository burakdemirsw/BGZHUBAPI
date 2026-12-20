using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Application.Services.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.Services;
using Wms.Domain.Enums;
using Wms.Persistance.Concretes.Services.Transfers;

namespace Wms.Persistance.Concretes.Services.ItemImport.Webhook
{
    /// <summary>
    /// Sıradaki ürün bildirimlerini aktarır (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Her bildirim kendi
    /// scope'unda, şirketin firma veritabanıyla çalışır; birinin hatası diğerlerini durdurmaz. Ürünün sonucu Ürün Aktarımları'na kart
    /// aktarımının kendisi yazar. Site API'sine aynı anda çok istek gitmesin diye az sayıda bildirim birlikte işlenir.
    /// </summary>
    public sealed class WmsItemWebhookWorker(
        IServiceScopeFactory scopeFactory,
        ICompanyDatabaseDirectory companyDatabases,
        WmsItemWebhookQueue queue,
        ILogger<WmsItemWebhookWorker> logger) : BackgroundService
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
                        await ImportAsync(notice, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "WMS: bildirimi gelen ürün aktarılamadı. CompanyId={CompanyId}, Provider={Provider}, ProductId={ProductId}",
                            notice.CompanyId, notice.ProviderCode, notice.ProductId);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Uygulama kapanıyor
            }
        }

        private async Task ImportAsync(WmsItemNotice notice, CancellationToken cancellationToken)
        {
            // Sıradayken firma veritabanı kapatılmış olabilir.
            if (!companyDatabases.HasDatabase(notice.CompanyId))
                return;

            await using var scope = scopeFactory.CreateAsyncScope();
            var services = scope.ServiceProvider;
            services.GetRequiredService<IWmsTenantScope>().Use(notice.CompanyId);

            // Sıradayken yöntem değiştirilmiş ya da şirketin işleri durdurulmuş olabilir.
            if (await services.GetRequiredService<WmsTransferWebhookGate>()
                    .GetClosedReasonAsync(notice.CompanyId, notice.CompanyExtensionId, WmsIntegrationEntityType.Product, cancellationToken) is not null
                || await services.GetRequiredService<ISubscriptionServiceGate>().IsStoppedAsync(notice.CompanyId, null, cancellationToken))
                return;

            var result = await services.GetRequiredService<IWmsItemSyncService>().ImportByProductIdAsync(
                new WmsImportItemByProductIdRequest(notice.CompanyId, notice.ProviderCode, notice.ProductId), null, cancellationToken);
            if (result.FetchedCount == 0)
                logger.LogWarning("WMS: bildirimi gelen ürün sitede bulunamadı. CompanyId={CompanyId}, Provider={Provider}, ProductId={ProductId}",
                    notice.CompanyId, notice.ProviderCode, notice.ProductId);
        }
    }
}
