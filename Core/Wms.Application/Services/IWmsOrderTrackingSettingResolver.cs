using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Return;

namespace Wms.Application.Services
{
    /// <summary>
    /// Sipariş takip ekranının şirket ayarlarını çözümler (dbo.WmsOrderTrackingSettings).
    /// Ayar satırı yoksa veya marka adı boşsa şirketin adına düşer.
    /// </summary>
    public interface IWmsOrderTrackingSettingResolver
    {
        /// <summary>
        /// Şirketin marka adı, logosu ve SMS sağlayıcı kodunu döner.
        /// Şirket bulunamazsa <c>WmsErrors</c> yerine null döner; çağıran karar verir.
        /// </summary>
        Task<WmsOrderTrackingBrandResponse?> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default);
    }
}
