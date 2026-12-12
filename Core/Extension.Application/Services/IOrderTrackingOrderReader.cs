using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Sipariş takip / iade / sipariş gönderisi akışlarının ortak sipariş okuması: sipariş numarasını ve
    /// extension'ı doğrular (sağlayıcı destekleniyor mu, şirkette etkin mi), siparişi extension'ın
    /// sağlayıcısından (<see cref="IOrderTrackingOrderProvider"/>) okur.
    /// </summary>
    public interface IOrderTrackingOrderReader
    {
        /// <summary>
        /// Siparişi okur. Sipariş numarası boşsa, extension yok / desteklenmiyor / şirkette kapalıysa ya da
        /// sipariş sağlayıcıda yoksa <c>AppErrors.OrderTracking*</c> fırlatılır. Dönen model maskelenmemiştir.
        /// </summary>
        Task<OrderTrackingProviderOrder> ReadAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);
    }
}
