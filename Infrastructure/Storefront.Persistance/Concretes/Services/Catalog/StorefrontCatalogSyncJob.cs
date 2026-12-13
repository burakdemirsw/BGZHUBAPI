using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Site chatbotu ürün dizini senkronunun zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_CATALOG_SYNC). Görev
/// kısa aralıkla sırayı kontrol eder; eklenti başına tam tarama IntervalMinutes'ta bir, ürün bildirimi gelen sitede gece bir kez
/// (ya da panelden istenince) yapılır.
/// </summary>
public sealed class StorefrontCatalogSyncJob(
    IStorefrontCatalogService catalogService,
    IOptions<StorefrontCatalogSyncOptions> options) : IScheduledJob
{
    private readonly StorefrontCatalogSyncOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontCatalogSync,
        "Site chatbotu ürün dizini",
        "Site chatbotu açık şirketlerin e-ticaret ürünlerini sohbet aramasının dizinine yazar (takip: dbo.StorefrontCatalogSyncStates).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        null,
        // Büyük kataloglarda tam tarama uzun sürebilir; kilit bir saat tutulur.
        3600,
        [
            BackgroundJobSettingSeed.Int(nameof(StorefrontCatalogSyncOptions.IntervalMinutes), "Tarama aralığı (dk)", "Ürün bildirimi (webhook) gelmeyen mağazada iki tam ürün taraması arasındaki süre.", _defaults.IntervalMinutes, 15, 10080),
            BackgroundJobSettingSeed.Int(nameof(StorefrontCatalogSyncOptions.NightlyScanHour), "Gece tarama saati", "Ürün bildirimi (webhook) gelen mağaza günde bir kez, bu saatten sonra baştan taranır (Türkiye saati, 0-23).", _defaults.NightlyScanHour, 0, 23),
            BackgroundJobSettingSeed.Int(nameof(StorefrontCatalogSyncOptions.MaxPages), "En fazla sayfa", "Bir taramada okunacak en fazla sayfa (sayfa başına 100 ürün).", _defaults.MaxPages, 1, 2000)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var results = await catalogService.SyncDueAsync(cancellationToken);
        return results.Sum(r => r.ProductCount);
    }
}
