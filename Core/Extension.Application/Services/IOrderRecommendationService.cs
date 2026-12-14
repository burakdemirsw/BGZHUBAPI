using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>Sipariş sayfasında önerilecek ürünler; siteyi extension koduna göre seçer ve sonucu kısa süre saklar.</summary>
    public interface IOrderRecommendationService
    {
        /// <summary>
        /// Önerilen ürünler. Öneri sayfanın asıl işi değildir: site okunamazsa hata loglanır ve boş liste döner; ürün
        /// önerilemeyen sitede de boştur.
        /// </summary>
        Task<IReadOnlyList<OrderRecommendedProduct>> GetAsync(
            Guid companyId,
            string extensionCode,
            OrderRecommendationQuery query,
            CancellationToken cancellationToken = default);
    }
}
