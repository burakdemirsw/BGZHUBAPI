using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.StockAlert;

/// <summary>
/// "Gelince haber ver" SMS'lerinin yedek işi (dbo.BackgroundJobs: STOREFRONT_STOCK_ALERT). Haberi sitenin ürün bildirimi (webhook)
/// hemen gönderir; bu iş bildirim göndermeyen sitelerin ürünlerini, gece bekletilenleri ve hata alanları tamamlar.
/// </summary>
public sealed class StorefrontStockAlertJob(IStorefrontStockAlertSender sender) : IScheduledJob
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
        => await sender.SendDueAsync(cancellationToken);
}
