using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Transfer;

namespace Wms.Application.Services
{
    /// <summary>
    /// Şirketin ürün ve sipariş aktarımını mağaza bazında açıp kapatması ve yöntemini seçmesi (RAFTAKİP → Ayarlar): arka plan servisi
    /// (WMS_ITEM_SYNC, WMS_ORDER_SYNC tarar), webhook (site bildirir) ya da manuel ("Şimdi aktar"). Mağazanın aktarımı tek yöntemle
    /// çalışır. Şirketin seçimi WmsSyncStates'tedir ve satırı olmayan mağaza kapalıdır. Yazan metotlar güncel durumu döner.
    /// </summary>
    public interface IWmsTransferService
    {
        Task<WmsTransferOverview> GetOverviewAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Mağazanın ürün ya da sipariş aktarımını açar / kapatır ve yöntemini değiştirir. Arka plan servisinde ilk tarama, webhook'ta ilk
        /// aktarım hemen sıraya alınır; manuelde "Şimdi aktar" beklenir. Webhook seçilince bildirim adresi bizim kaydettiğimiz sitede (ikas)
        /// kaydedilir.
        /// </summary>
        Task<WmsTransferOverview> SetStoreAsync(UpdateWmsStoreTransferRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Açık aktarımı, yöntemi ne olursa olsun bir kez beklemeden çalıştırır.</summary>
        Task<WmsTransferOverview> RunNowAsync(RunWmsTransferRequest request, Guid userId, CancellationToken cancellationToken = default);
    }
}
