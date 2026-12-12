using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Options;
using OrderSms.Application.DTOs;
using OrderSms.Application.Services;

namespace OrderSms.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// E-Ticaret SMS gönderiminin zamanlanmış işi (dbo.BackgroundJobs: ORDER_SMS_DISPATCH). Uygulaması açık şirketlerin
/// e-ticaret sitesinden durumu değişen siparişleri tarar ve SMS gönderir; şirket bazında açma E-Ticaret SMS ayarındadır.
/// </summary>
public sealed class OrderSmsDispatchJob(
    IOrderSmsDispatchService dispatchService,
    IOptions<OrderSmsDispatchOptions> options) : IScheduledJob
{
    private readonly OrderSmsDispatchOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.OrderSmsDispatch,
        "E-Ticaret SMS gönderimi",
        "E-Ticaret SMS uygulaması açık şirketlerin e-ticaret sitesinden durumu değişen siparişleri okur ve SMS terminaliyle bilgilendirme SMS'i gönderir (kayıt: dbo.OrderSmsMessages). Ticimax bildirimi (webhook) gelen sitelerde SMS bildirimle anında gider; bu iş kaçan bildirimleri ve yedek taramayı yapar.",
        _defaults.Enabled,
        _defaults.PollSeconds,
        null,
        // Çok şirketli turda site ve SMS çağrıları sürebilir; kilit 15 dk tutulur.
        900,
        [
            BackgroundJobSettingSeed.Int(nameof(OrderSmsDispatchOptions.OverlapMinutes), "Örtüşme payı (dk)", "Tarama penceresi bir öncekiyle bu kadar dakika örtüşür; sitede geç yazılan durum değişiklikleri kaçmaz.", _defaults.OverlapMinutes, 0, 60),
            BackgroundJobSettingSeed.Int(nameof(OrderSmsDispatchOptions.WebhookFallbackScanMinutes), "Bildirimli sitede yedek tarama (dk)", "Ticimax bildirimi gelen sitede SMS bildirimle anında gider; tarama yalnız kaçan bildirimler için bu aralıkla yapılır. Geriye bakma süresi her şirketin E-Ticaret SMS ayarındadır.", _defaults.WebhookFallbackScanMinutes, 5, 1440),
            BackgroundJobSettingSeed.Int(nameof(OrderSmsDispatchOptions.MaxOrdersPerRun), "Turda en fazla sipariş", "Bir şirkette bir turda okunacak en fazla sipariş.", _defaults.MaxOrdersPerRun, 10, 5000),
            BackgroundJobSettingSeed.Int(nameof(OrderSmsDispatchOptions.MaxTryCount), "En fazla deneme", "Başarısız SMS en fazla bu kadar denenir.", _defaults.MaxTryCount, 1, 10),
            BackgroundJobSettingSeed.Int(nameof(OrderSmsDispatchOptions.RetryDelayMinutes), "Yeniden deneme aralığı (dk)", "Başarısız SMS'in yeniden denenmesi ve takip numarasının yeniden sorulması için beklenen süre.", _defaults.RetryDelayMinutes, 1, 1440),
            BackgroundJobSettingSeed.Int(nameof(OrderSmsDispatchOptions.TrackingWaitHours), "Takip numarası bekleme (saat)", "Metni takip numarası isteyen SMS en fazla bu kadar saat bekletilir; numara gelmezse gönderilmez.", _defaults.TrackingWaitHours, 1, 168)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var results = await dispatchService.RunDueAsync(cancellationToken);
        return results.Sum(r => r.SentCount);
    }
}
