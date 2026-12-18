using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Kuyruktaki bildirim SMS'lerini gönderir (kuyruk tüketicisi; zamanlanmış iş değildir). Her iş kendi scope'unda çalışır, bir işin
    /// hatası diğerlerini durdurmaz.
    /// </summary>
    public sealed class NotificationSmsSender(
        IServiceScopeFactory scopeFactory, NotificationSmsQueue queue, ILogger<NotificationSmsSender> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var job in queue.ReadAllAsync(stoppingToken))
                {
                    try
                    {
                        await using var scope = scopeFactory.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<NotificationSmsDeliveryService>().DeliverAsync(job, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "Bildirim SMS'leri gönderilemedi. CompanyId={CompanyId} TypeCode={TypeCode} Alıcı sayısı: {Count}",
                            job.CompanyId, job.TypeCode, job.UserIds.Count);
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
