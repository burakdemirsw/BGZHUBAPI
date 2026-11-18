using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Siparişi kargo firmasına bildirecek taraf (WMS sipariş gönderisi) için siparişi sağlayıcıdan
    /// okur: durum, kapıda ödeme ve alıcı bilgisi. Sipariş takip ekranının sağlayıcı kuralları
    /// (<see cref="IOrderTrackingService"/>) aynen geçerlidir; şu an yalnızca Ticimax desteklenir.
    /// </summary>
    public interface IOrderShipmentSourceService
    {
        /// <summary>
        /// Siparişin gönderi bilgilerini okur. Sağlayıcı desteklenmiyorsa, extension şirkette açık değilse
        /// veya sipariş yoksa <c>AppErrors.OrderTracking*</c> fırlatılır.
        /// </summary>
        Task<OrderShipmentSourceResponse> GetAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);
    }
}
