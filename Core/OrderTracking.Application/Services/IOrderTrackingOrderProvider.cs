using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Sipariş takip ve iade akışının sipariş kaynağı. Her sağlayıcı (Ticimax, ikas ...) siparişini
    /// sağlayıcıdan bağımsız <see cref="OrderTrackingProviderOrder"/>'a çevirir. Yeni bir sağlayıcı eklemek
    /// için bu arayüz uygulanır, DI'a kaydedilir ve kodu <see cref="OrderTrackingProviderCodes.Supported"/>'a eklenir;
    /// sipariş takip / iade servisleri değişmez. Yalnız site sohbetinde okunacak sağlayıcı (Shopify)
    /// <see cref="OrderTrackingProviderCodes.Readable"/>'a yazılır.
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

        /// <summary>
        /// Üyenin (sağlayıcıdaki kimliğiyle) son siparişleri, en yeni önce; siparişi yoksa boş liste. Sağlayıcı üyeye göre
        /// arayamıyorsa null döner. Bağlantı / API hataları fırlatılır.
        /// </summary>
        Task<IReadOnlyList<OrderTrackingProviderOrder>?> GetOrdersByCustomerAsync(
            Guid companyId,
            string externalCustomerId,
            int limit,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<OrderTrackingProviderOrder>?>(null);

        /// <summary>
        /// Aralıkta (UTC, bitiş hariç) verilmiş geçerli siparişlerin sayısı: iptal edilmiş, taslak ve ödemesi tamamlanmamış
        /// siparişler sayılmaz. Sağlayıcı sayamıyorsa ya da sipariş sayısı sayılamayacak kadar çoksa null döner.
        /// Bağlantı / API hataları fırlatılır.
        /// </summary>
        Task<int?> CountOrdersAsync(
            Guid companyId,
            DateTime startUtc,
            DateTime endUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult<int?>(null);
    }
}
