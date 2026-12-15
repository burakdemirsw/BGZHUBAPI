using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Müşterinin sipariş sayfasındaki kampanya şeridi ve önerilen ürünler (<c>dbo.WmsOrderTrackingPromotions</c>, şirket
    /// başına tek satır). Ayarları panel ayarlarının bir bölümüdür: kullanıcının şirkete erişimini çağıran
    /// (<see cref="IWmsOrderTrackingPanelSettingService"/>) doğrular.
    /// </summary>
    public interface IWmsOrderTrackingPromotionService
    {
        /// <summary>Şirketin ayarları; kaydı yoksa kapalı hâli.</summary>
        Task<WmsOrderTrackingPromotionDto> GetAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Ayarları doğrular ve izlenen bağlama işler; yazma çağıranın SaveChanges'indedir. Hiç açılmamış ayar için satır
        /// açılmaz.
        /// </summary>
        Task ApplyAsync(
            Guid userId,
            Guid companyId,
            WmsOrderTrackingPromotionDto promotion,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Müşterinin sayfasında gösterilecekler (müşteriye açık). Ürünler siteden okunur; okunamazsa liste boş döner.
        /// </summary>
        Task<WmsOrderTrackingPromotionsResponse> GetForOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);
    }
}
