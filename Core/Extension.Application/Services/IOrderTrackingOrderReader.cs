using System;
using System.Collections.Generic;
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

        /// <summary>
        /// Üyenin (sağlayıcıdaki kimliğiyle) son siparişleri, en yeni önce; siparişi yoksa ya da sağlayıcı üyeye göre
        /// arayamıyorsa boş liste. Extension denetimi ve maskeleme <see cref="ReadAsync"/> ile aynıdır.
        /// </summary>
        Task<IReadOnlyList<OrderTrackingProviderOrder>> ReadByCustomerAsync(
            Guid companyId,
            Guid extensionId,
            string externalCustomerId,
            int limit,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Aralıkta (UTC, bitiş hariç) sitede verilmiş geçerli siparişlerin sayısı; sayılamıyorsa null. Sonuç kısa süre
        /// saklanır (site her rapor açılışında yeniden taranmaz). Extension denetimi <see cref="ReadAsync"/> ile aynıdır.
        /// </summary>
        Task<int?> CountAsync(
            Guid companyId,
            Guid extensionId,
            DateTime startUtc,
            DateTime endUtc,
            CancellationToken cancellationToken = default);
    }
}
