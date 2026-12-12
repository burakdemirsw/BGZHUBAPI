using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Sipariş takip ve iade akışının sipariş kaynağı. Her sağlayıcı (Ticimax, ikas ...) siparişini
    /// sağlayıcıdan bağımsız <see cref="OrderTrackingProviderOrder"/>'a çevirir. Yeni bir sağlayıcı eklemek
    /// için bu arayüz uygulanır, DI'a kaydedilir ve kodu <see cref="OrderTrackingProviderCodes.Supported"/>'a eklenir;
    /// sipariş takip / iade servisleri değişmez.
    /// </summary>
    public interface IOrderTrackingOrderProvider
    {
        /// <summary><c>ExtensionDefinitions.Code</c> (küçük harf), örn. <c>ticimax</c>.</summary>
        string ProviderCode { get; }

        /// <summary>
        /// Siparişi sipariş numarasıyla okur; sağlayıcıda yoksa null döner. Bağlantı / API hataları fırlatılır.
        /// </summary>
        Task<OrderTrackingProviderOrder?> GetOrderAsync(
            Guid companyId,
            string orderNumber,
            CancellationToken cancellationToken = default);
    }
}
