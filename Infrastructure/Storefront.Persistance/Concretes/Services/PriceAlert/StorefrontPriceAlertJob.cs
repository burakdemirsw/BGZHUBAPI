using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.PriceAlert;

/// <summary>
/// "Fiyatı düşünce haber ver" SMS'lerinin zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_PRICE_ALERT). Ürün dizinine bakar;
/// dizini sitenin ürün bildirimi ya da ürün taraması güncellediği için haber ikisinden de doğar. SMS yalnız belirlenen saatlerde gider.
/// </summary>
public sealed class StorefrontPriceAlertJob(
    IStorefrontPriceAlertSender sender,
    IBackgroundJobService backgroundJobService) : IScheduledJob
{
    private static readonly StorefrontPriceAlertOptions Defaults = new();

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontPriceAlert,
        "Sohbette \"fiyatı düşünce haber ver\" SMS'leri",
        "Bir ürünün fiyatını bekleyen ziyaretçilere, ürünün fiyatı düşünce SMS gönderir (takip: dbo.StorefrontPriceAlerts).",
        IsEnabled: true,
        IntervalSeconds: 60,
        MaxParallelism: null,
        LockTimeoutSeconds: 900,
        [
            BackgroundJobSettingSeed.Int(nameof(StorefrontPriceAlertOptions.StartHour), "Başlangıç saati", "Bu saatten önce SMS gönderilmez (Türkiye saati).", Defaults.StartHour, 0, 23),
            BackgroundJobSettingSeed.Int(nameof(StorefrontPriceAlertOptions.EndHour), "Bitiş saati", "Bu saatten sonra SMS gönderilmez; gece düşen fiyatın haberi sabah verilir (Türkiye saati).", Defaults.EndHour, 1, 24),
            BackgroundJobSettingSeed.Int(nameof(StorefrontPriceAlertOptions.MinDropPercent), "En az düşüş (%)", "Fiyat bundan az düştüyse haber verilmez; kuruş farkları için SMS gitmesin.", Defaults.MinDropPercent, 0, 50)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.StorefrontPriceAlert, Defaults, cancellationToken);
        var hour = StorefrontWorkingHours.ToTurkeyTime(DateTime.UtcNow).Hour;
        return hour >= settings.StartHour && hour < settings.EndHour
            ? await sender.SendDueAsync(settings.MinDropPercent, cancellationToken)
            : 0;
    }
}
