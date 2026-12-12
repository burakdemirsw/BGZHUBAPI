using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderSms.Application.DTOs;
using OrderSms.Application.Services;

namespace OrderSms.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Kuyruktaki bildirimleri işler (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Toplu durum
/// değişikliğinde (ör. yüzlerce sipariş kargoya verildi) beklemesin diye birkaç bildirim aynı anda işlenir; her bildirim
/// kendi scope'unda çalışır, birinin hatası diğerlerini durdurmaz. Aynı sipariş + durum için SMS yine bir kez açılır
/// (tekil indeks). Ayrıca takip turunu çalıştırır: bildirimle açılan işin kalanı (kuyruğun kaçırdığı / başarısız
/// bildirimler, başarısız SMS'ler, takip numarası bekleyen kayıtlar) FollowUpSeconds aralığıyla yeniden ele alınır.
/// </summary>
public sealed class OrderSmsWebhookWorker(
    IServiceScopeFactory scopeFactory,
    OrderSmsWebhookQueue queue,
    IOptions<OrderSmsDispatchOptions> options,
    ILogger<OrderSmsWebhookWorker> logger) : BackgroundService
{
    private const int Parallelism = 4;

    /// <summary>Takip turunun en kısa aralığı (sn); ayar bundan küçükse bu kullanılır.</summary>
    private const int MinFollowUpSeconds = 30;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(Enumerable.Range(0, Parallelism)
            .Select(_ => ConsumeAsync(stoppingToken))
            .Append(RunFollowUpsAsync(stoppingToken)));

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
                    // Bildirim kayıtta kalır; takip turu yeniden dener.
                    logger.LogError(ex, "E-Ticaret SMS: bildirim kuyruktan işlenemedi. EventId={EventId}", eventId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor
        }
    }

    private async Task RunFollowUpsAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(options.Value.FollowUpSeconds, MinFollowUpSeconds));
        try
        {
            // İlk tur bir aralık sonradır: yayın sırasında kapanmakta olan eski süreçle aynı kayıtlar iki kez denenmesin.
            using var timer = new PeriodicTimer(interval);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IOrderSmsDispatchService>().RunFollowUpsAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "E-Ticaret SMS: takip turu çalıştırılamadı.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor
        }
    }
}
