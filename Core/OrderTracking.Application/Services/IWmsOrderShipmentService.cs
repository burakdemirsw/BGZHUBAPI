using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using OrderTracking.Application.DTOs.OrderShipment;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Siparişin iade talebinden bağımsız kargo gönderisi: siparişi kargo firmasına bildirir ve
    /// sonucu dbo.WmsOrderShipments'a yazar. Gönderi firmaya <c>ICargoSenderService</c> (Extension)
    /// üzerinden gider; alıcı ve kapıda ödeme bilgisi sağlayıcıdan (<c>IOrderShipmentSourceService</c>)
    /// okunur. Bir siparişe birden çok gönderi açılabilir.
    /// </summary>
    public interface IWmsOrderShipmentService
    {
        /// <summary>Şirketin gönderileri, en yeniden eskiye (sipariş / kargo / takip numarasında arama).</summary>
        Task<PagedResult<WmsOrderShipmentResponse>> GetPagedAsync(
            PaginationRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Siparişi kargo firmasına bildirir ve kaydeder; yanıtta kargo numarası (referans) döner.
        /// İptal edilmiş siparişe gönderi açılmaz (<c>WmsErrors.OrderShipmentOrderCancelled</c>).
        /// </summary>
        Task<WmsOrderShipmentResponse> CreateAsync(
            CreateWmsOrderShipmentRequest request,
            Guid userId,
            string? createdIp = null,
            CancellationToken cancellationToken = default);
    }
}
