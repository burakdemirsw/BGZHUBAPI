using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderSms.Application.Services;

namespace OrderSms.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Kuyruktaki bildirimleri işler (kuyruk tüketicisi; zamanlanmış iş değildir). Toplu durum değişikliğinde (ör. yüzlerce
/// sipariş kargoya verildi) beklemesin diye birkaç bildirim aynı anda işlenir; her bildirim kendi scope'unda çalışır,
/// birinin hatası diğerlerini durdurmaz. Aynı sipariş + durum için SMS yine bir kez açılır (tekil indeks).
/// </summary>
public sealed class OrderSmsWebhookWorker(
    IServiceScopeFactory scopeFactory,
    OrderSmsWebhookQueue queue,
    ILogger<OrderSmsWebhookWorker> logger) : BackgroundService
{
    private const int Parallelism = 4;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(Enumerable.Range(0, Parallelism).Select(_ => ConsumeAsync(stoppingToken)));

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var eventId in queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IOrderSmsWebhookService>().ProcessAsync(eventId, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    // Bildirim kayıtta kalır; arka plan işi yeniden dener.
                    logger.LogError(ex, "E-Ticaret SMS: bildirim kuyruktan işlenemedi. EventId={EventId}", eventId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor
        }
    }
}
