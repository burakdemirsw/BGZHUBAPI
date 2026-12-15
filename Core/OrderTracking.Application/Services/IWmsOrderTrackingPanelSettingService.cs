using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Müşteri paneli ayar ekranı. Ayarlar iki yerde durur: görünüm, destek ve SMS metinleri
    /// <c>dbo.WmsOrderTrackingSettings</c>'te, süreler ve iade talebi anahtarı şirket ayarlarında
    /// (<c>dbo.CompanySettings</c>). Ekran ikisini tek form olarak okur ve kaydeder.
    /// </summary>
    public interface IWmsOrderTrackingPanelSettingService
    {
        /// <summary>Şirketin ayarları; kullanıcı şirkete erişemiyorsa 403.</summary>
        Task<WmsOrderTrackingPanelSettingsResponse> GetAsync(
            Guid userId,
            Guid companyId,
            CancellationToken cancellationToken = default);

        /// <summary>Bütün alanları doğrulayıp kaydeder ve güncel hâlini döner. Varsayılana eşit değer saklanmaz.</summary>
        Task<WmsOrderTrackingPanelSettingsResponse> SaveAsync(
            Guid userId,
            SaveWmsOrderTrackingPanelSettingsRequest request,
            CancellationToken cancellationToken = default);
    }
}
