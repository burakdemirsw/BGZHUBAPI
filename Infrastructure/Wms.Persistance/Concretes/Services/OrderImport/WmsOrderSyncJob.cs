using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Options;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// WMS sipariş senkronunun zamanlanmış işi (dbo.BackgroundJobs: WMS_ORDER_SYNC). Her çalışmada tüm şirketlerin
    /// senkronu açık mağazalarından sipariş çeker; mağaza bazındaki takip WmsSyncStates'tedir.
    /// </summary>
    public sealed class WmsOrderSyncJob : IScheduledJob
    {
        private readonly IWmsOrderSyncService _syncService;
        private readonly WmsOrderSyncOptions _defaults;

        public WmsOrderSyncJob(IWmsOrderSyncService syncService, IOptions<WmsOrderSyncOptions> options)
        {
            _syncService = syncService;
            _defaults = options.Value;
        }

        public BackgroundJobDefinition Definition => new(
            BackgroundJobCodes.WmsOrderSync,
            "WMS sipariş senkronu",
            "Pazaryeri / website siparişlerini mağaza bazında çekip WMS'e aktarır (takip: dbo.WmsSyncStates).",
            _defaults.Enabled,
            _defaults.IntervalMinutes * 60,
            null,
            // Tüm mağazaların taranması uzun sürebilir; kilit bir saat tutulur.
            3600,
            [
                BackgroundJobSettingSeed.Int(nameof(WmsOrderSyncOptions.IntervalMinutes), "Mağaza tarama aralığı (dk)", "Mağaza bazında iki tarama arasındaki en kısa süre.", _defaults.IntervalMinutes, 1, 1440),
                BackgroundJobSettingSeed.Int(nameof(WmsOrderSyncOptions.InitialLookbackDays), "Geriye bakma (gün)", "Hiç çekilmemiş mağazada geriye dönük taranan gün.", _defaults.InitialLookbackDays, 1, 90),
                BackgroundJobSettingSeed.Int(nameof(WmsOrderSyncOptions.OverlapMinutes), "Örtüşme (dk)", "Son senkron tarihinden geriye tekrar bakılan süre; durum değişiklikleri bu pencerede yakalanır.", _defaults.OverlapMinutes, 0, 43200),
                BackgroundJobSettingSeed.Int(nameof(WmsOrderSyncOptions.MaxOrdersPerRun), "Tarama başına sipariş", "Bir taramada mağaza başına aktarılan en fazla sipariş (0 = sınırsız).", _defaults.MaxOrdersPerRun, 0, 100000)
            ]);

        public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        {
            var results = await _syncService.SyncAllAsync(cancellationToken);
            return results.Sum(r => r.FetchedCount);
        }
    }
}
