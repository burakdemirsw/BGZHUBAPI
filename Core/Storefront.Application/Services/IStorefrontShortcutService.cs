using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetin yönlendirmeleri: balondaki ve sohbetin başındaki düğmeler ile asistanın gösterdiği sayfalar (sipariş takip,
/// iade koşulları vb.). Ayar hiç kaydedilmediyse yalnız sipariş takip yönlendirmesi vardır.
/// </summary>
public interface IStorefrontShortcutService
{
    /// <summary>Kayıtlı ayar; hiç kaydedilmediyse varsayılan liste.</summary>
    IReadOnlyList<StorefrontShortcutSetting> GetSettings(StorefrontWidget widget);

    /// <summary>Ayarı doğrulayıp widget'a yazar (kaydetmez).</summary>
    void Apply(StorefrontWidget widget, IReadOnlyList<StorefrontShortcutSetting> settings);

    /// <summary>Şirketin müşteriye açık sipariş takip sayfası; site Sipariş Takip &amp; İade'de kullanılmıyorsa null.</summary>
    Task<string?> GetOrderTrackingUrlAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);

    /// <summary>Widget'taki düğmeler, adresleri çözülmüş olarak. Kullanılmayan sipariş takip sayfası listede yer almaz.</summary>
    Task<IReadOnlyList<StorefrontShortcutResponse>> GetButtonsAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asistanın ziyaretçiye gösterebileceği sayfalar (Url dolu). Sipariş takip sayfası kullanılıyorsa düğmesi kaldırılmış
    /// olsa da ilk sırada yer alır: siparişini soran ziyaretçi her durumda oraya yönlendirilir.
    /// </summary>
    Task<IReadOnlyList<StorefrontShortcutSetting>> GetAssistantLinksAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);
}
