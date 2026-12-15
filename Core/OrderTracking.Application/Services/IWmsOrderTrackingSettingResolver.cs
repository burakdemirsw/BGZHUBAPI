using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Sipariş takip ekranının şirket ayarlarını çözümler (dbo.WmsOrderTrackingSettings).
    /// Ayar satırı yoksa veya marka adı boşsa şirketin adına düşer.
    /// </summary>
    public interface IWmsOrderTrackingSettingResolver
    {
        /// <summary>
        /// Şirketin müşteri sayfasındaki görünümü (marka, renk, metinler, destek bilgileri), SMS sağlayıcı kodu ve sayfanın
        /// bilmesi gereken kurallar (iade talebi açık mı, yeni kod için bekleme süresi).
        /// Şirket bulunamazsa <c>WmsErrors</c> yerine null döner; çağıran karar verir.
        /// </summary>
        Task<WmsOrderTrackingBrandResponse?> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default);
    }
}
