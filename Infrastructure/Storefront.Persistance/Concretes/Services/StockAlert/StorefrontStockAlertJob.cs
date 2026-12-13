using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.StockAlert;

/// <summary>
/// "Gelince haber ver" SMS'lerinin zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_STOCK_ALERT). Ürün dizinine bakar; dizini
/// sitenin ürün bildirimi ya da ürün taraması güncellediği için haber ikisinden de doğar. SMS yalnız belirlenen saatlerde gider.
/// </summary>
public sealed class StorefrontStockAlertJob(
    IStorefrontStockAlertSender sender,
    IBackgroundJobService backgroundJobService) : IScheduledJob
{
    private static readonly StorefrontStockAlertOptions Defaults = new();

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontStockAlert,
        "Sohbette \"gelince haber ver\" SMS'leri",
        "Stokta olmayan ürünü bekleyen ziyaretçilere, ürün yeniden satışa girince SMS gönderir (takip: dbo.StorefrontStockAlerts).",
        IsEnabled: true,
        IntervalSeconds: 60,
        MaxParallelism: null,
        LockTimeoutSeconds: 900,
        [
            BackgroundJobSettingSeed.Int(nameof(StorefrontStockAlertOptions.StartHour), "Başlangıç saati", "Bu saatten önce SMS gönderilmez (Türkiye saati).", Defaults.StartHour, 0, 23),
            BackgroundJobSettingSeed.Int(nameof(StorefrontStockAlertOptions.EndHour), "Bitiş saati", "Bu saatten sonra SMS gönderilmez; gece gelen ürünün haberi sabah verilir (Türkiye saati).", Defaults.EndHour, 1, 24)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.StorefrontStockAlert, Defaults, cancellationToken);
        var hour = StorefrontWorkingHours.ToTurkeyTime(DateTime.UtcNow).Hour;
        return hour >= settings.StartHour && hour < settings.EndHour
            ? await sender.SendDueAsync(cancellationToken)
            : 0;
    }
}
