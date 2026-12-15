using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// İade yerine değişim: müşteri aynı ürünün başka bedenini / rengini seçer, talep onaylanınca personel değişim siparişini
    /// açar. Sipariş kendiliğinden açılmaz.
    /// </summary>
    public interface IWmsReturnClaimExchangeService
    {
        /// <summary>Siparişin sitesinde ürün seçenekleri okunabiliyor mu.</summary>
        bool IsSupported(string extensionCode);

        /// <summary>Siparişin sitesinde değişim siparişi buradan açılabiliyor mu.</summary>
        bool CanCreateOrder(string extensionCode);

        /// <summary>Satırların yerine istenebilecek seçenekler. Şirket değişimi açmadıysa ya da site desteklemiyorsa boş liste.</summary>
        Task<List<WmsExchangeLineOptionsResponse>> GetOptionsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Talep açılırken müşterinin seçimlerini siteyle doğrular ve <paramref name="lines"/> sırasıyla döner. Seçim eksikse ya
        /// da ürün stokta kalmadıysa <c>WmsErrors.ReturnClaimExchange*</c> fırlatılır.
        /// </summary>
        Task<IReadOnlyList<WmsExchangeSelection>> ResolveSelectionsAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            IReadOnlyList<WmsExchangeSelectionRequest> lines,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Onaylanmış değişim talebinin siparişini sitede açar ya da mağazanın kendi açtığı siparişin numarasını talebe yazar.
        /// Talebin siparişi zaten varsa hata fırlatılır.
        /// </summary>
        Task<WmsReturnClaimExchangeOrderResponse> CreateOrderAsync(
            Guid userId,
            WmsReturnClaimExchangeOrderRequest request,
            CancellationToken cancellationToken = default);
    }
}
