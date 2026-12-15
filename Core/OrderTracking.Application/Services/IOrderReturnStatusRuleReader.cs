using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Şirketin site bazındaki iade / sipariş durumu kuralı (Sipariş Takip &amp; İade → Ayarlar → Sipariş Durumu). Kural
    /// <c>dbo.WmsReturnClaimOrderStatusSettings</c>'tedir; implementasyon <c>WmsOrderReturnStatusRuleReader</c>'dır.
    /// </summary>
    public interface IOrderReturnStatusRuleReader
    {
        /// <summary>Sitenin kuralı; şirket ayarı hiç açmadıysa null (sipariş durumu değişmez).</summary>
        /// <param name="extensionCode">Siparişin sitesi (<c>ExtensionDefinitions.Code</c>).</param>
        Task<OrderReturnStatusRule?> GetAsync(
            Guid companyId,
            string extensionCode,
            CancellationToken cancellationToken = default);
    }
}
