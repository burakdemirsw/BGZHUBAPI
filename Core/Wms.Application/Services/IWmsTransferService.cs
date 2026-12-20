using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Transfer;

namespace Wms.Application.Services
{
    /// <summary>
    /// Şirketin ürün ve sipariş aktarımını mağaza bazında açıp kapatması (RAFTAKİP → Ayarlar). Aktarımı zamanlanmış işler yapar
    /// (WMS_ITEM_SYNC, WMS_ORDER_SYNC); şirketin seçimi WmsSyncStates'tedir ve satırı olmayan mağaza kapalıdır. Yazan metotlar
    /// güncel durumu döner.
    /// </summary>
    public interface IWmsTransferService
    {
        Task<WmsTransferOverview> GetOverviewAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>Mağazanın ürün ya da sipariş aktarımını açar / kapatır. Açılınca ilk tarama hemen sıraya alınır.</summary>
        Task<WmsTransferOverview> SetStoreAsync(UpdateWmsStoreTransferRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Siparişi sitenin bildirimiyle hemen almayı açar / kapatır; bildirim adresini bizim kaydettiğimiz sitede (ikas) kaydeder.</summary>
        Task<WmsTransferOverview> SetOrderNoticeAsync(UpdateWmsOrderNoticeRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Açık aktarımı beklemeden çalıştırır.</summary>
        Task<WmsTransferOverview> RunNowAsync(RunWmsTransferRequest request, Guid userId, CancellationToken cancellationToken = default);
    }
}
