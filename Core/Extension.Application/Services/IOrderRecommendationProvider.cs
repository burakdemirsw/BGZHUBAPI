using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Müşterinin sipariş sayfasında önerilecek ürünleri e-ticaret sitesinden okur. Yeni site bu arayüzü uygular ve DI'a
    /// kaydedilir; uygulamayan sitede ürün önerilmez.
    /// </summary>
    public interface IOrderRecommendationProvider
    {
        /// <summary><c>ExtensionDefinitions.Code</c> (küçük harf), örn. <c>ticimax</c>.</summary>
        string ProviderCode { get; }

        /// <summary>
        /// Satışta, stokta ve görseli olan ürünler; siparişteki ürünler yer almaz. Sipariş bulunamazsa boş döner. Bağlantı /
        /// API hataları fırlatılır.
        /// </summary>
        Task<IReadOnlyList<OrderRecommendedProduct>> GetAsync(
            Guid companyId,
            OrderRecommendationQuery query,
            CancellationToken cancellationToken = default);
    }
}
