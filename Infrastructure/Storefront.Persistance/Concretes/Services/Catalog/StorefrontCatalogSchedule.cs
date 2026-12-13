using System;
using Storefront.Application.DTOs.Catalog;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Tam taramanın zamanı. Ürün bildirimi gelen sitede değişen ürün hemen yenilendiği için tam tarama yalnız gece bir kez
/// (kaçan bildirimlere karşı), bildirim gelmeyen sitede belirli aralıkla yapılır.
/// </summary>
internal static class StorefrontCatalogSchedule
{
    /// <summary>Başarısız senkronun yeniden denenmesi için beklenen en uzun süre (dakika).</summary>
    private const int FailedRetryMinutes = 30;

    /// <summary>Son bu kadar günde ürün bildirimi alınan site "bildirim gönderiyor" sayılır; bildirim kesilirse aralıklı taramaya dönülür.</summary>
    public const int WebhookActiveDays = 7;

    // Türkiye 2016'dan beri yaz saati uygulamaz.
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    public static bool IsWebhookActive(DateTime? lastNoticeDate, DateTime now)
        => lastNoticeDate is { } date && date >= now.AddDays(-WebhookActiveDays);

    public static bool IsDue(StorefrontCatalogSyncState? state, StorefrontCatalogSyncOptions settings, bool isWebhookActive, DateTime now)
    {
        if (state?.LastRunDate is not { } lastRun)
            return true;

        if (state.LastRunStatus == StorefrontCodes.SyncStatuses.Failed)
            return lastRun.AddMinutes(Math.Clamp(settings.IntervalMinutes, 1, FailedRetryMinutes)) <= now;

        return isWebhookActive
            ? lastRun < LastNightlyScan(settings.NightlyScanHour, now)
            : lastRun.AddMinutes(Math.Max(settings.IntervalMinutes, 1)) <= now;
    }

    /// <summary>Gece taramasının geçmişteki en yakın zamanı (UTC); saat Türkiye saatidir.</summary>
    private static DateTime LastNightlyScan(int hour, DateTime now)
    {
        var turkeyNow = now + TurkeyOffset;
        var scan = turkeyNow.Date.AddHours(Math.Clamp(hour, 0, 23));
        if (scan > turkeyNow)
            scan = scan.AddDays(-1);
        return scan - TurkeyOffset;
    }
}
