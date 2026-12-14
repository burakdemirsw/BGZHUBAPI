using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Options;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Services;

namespace SmartAlerts.Persistance.Concretes.Services.Check;

/// <summary>
/// Akıllı Uyarılar'ın zamanlanmış işi (dbo.BackgroundJobs: SMART_ALERT_CHECK). Kısa aralıkla çalışır; kanallar kendi
/// aralıklarında okunur (takip: dbo.SmartAlertSources), uyarılar her çalışmada değerlendirilir.
/// </summary>
public sealed class SmartAlertCheckJob(
    ISmartAlertCheckService checkService,
    IOptions<SmartAlertCheckOptions> options) : IScheduledJob
{
    private readonly SmartAlertCheckOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.SmartAlertCheck,
        "Akıllı Uyarılar kontrolü",
        "Uygulamayı açan şirketlerin siparişlerini, stoklarını ve fiyatlarını okur; uyarıları açar, kapatır ve bildirir (takip: dbo.SmartAlertSources).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        _defaults.MaxParallelism,
        // Büyük mağazanın ilk okuması uzun sürebilir; kilit bir saat tutulur.
        3600,
        [
            BackgroundJobSettingSeed.Int(nameof(SmartAlertCheckOptions.OrderIntervalMinutes), "Sipariş okuma aralığı (dk)", "Bir kanalın siparişlerinin iki okuması arasındaki süre.", _defaults.OrderIntervalMinutes, 5, 1440),
            BackgroundJobSettingSeed.Int(nameof(SmartAlertCheckOptions.ProductIntervalMinutes), "Stok ve fiyat okuma aralığı (dk)", "Bir sitenin stok ve fiyatlarının iki okuması arasındaki süre.", _defaults.ProductIntervalMinutes, 15, 1440),
            BackgroundJobSettingSeed.Int(nameof(SmartAlertCheckOptions.InitialLookbackDays), "Geriye bakma (gün)", "Kanal ilk izlendiğinde okunan geçmiş sipariş süresi.", _defaults.InitialLookbackDays, 7, 60),
            BackgroundJobSettingSeed.Int(nameof(SmartAlertCheckOptions.MaxProductPages), "En fazla ürün sayfası", "Bir taramada okunan en fazla sayfa (sayfa başına 100 ürün).", _defaults.MaxProductPages, 1, 2000)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        => await checkService.RunDueAsync(lease.MaxParallelism, cancellationToken);
}
