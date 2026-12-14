using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Şirketin site bazındaki iade / sipariş durumu kuralı (Sipariş Takip &amp; İade → Ayarlar → Sipariş Durumu). Kural WMS
    /// katmanındadır (<c>dbo.WmsReturnClaimOrderStatusSettings</c>); Extension katmanı WMS'e referans veremediği için bu
    /// sözleşme üzerinden okur, implementasyon Wms.Persistance'tadır.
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
