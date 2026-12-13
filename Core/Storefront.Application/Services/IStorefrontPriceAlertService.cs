using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Sohbette "fiyatı düşünce haber ver": ziyaretçinin numarası ürünün bugünkü fiyatıyla kaydedilir.</summary>
public interface IStorefrontPriceAlertService
{
    /// <summary>Mağaza bu özelliği açmış ve SMS terminalini seçmiş mi.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>Ürünün güncel fiyatını gösteren kart; ürün stokta değilse null ("gelince haber ver" önerilir).</summary>
    StorefrontPriceAlertCard? CreateCard(StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product);

    /// <summary>
    /// Ziyaretçinin isteğini kaydeder (kart düğmesi). Numara oturumdakidir, oturumda yoksa istekten alınır. Aynı numara aynı
    /// ürünü zaten bekliyorsa yeni kayıt açılmaz, beklenen fiyat bugünküyle güncellenir.
    /// </summary>
    Task<StorefrontActionResult> RegisterAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);
}
