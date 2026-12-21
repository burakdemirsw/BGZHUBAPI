using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbette "fiyatı düşünce haber ver": ziyaretçinin numarası ya da e-posta adresi ürünün bugünkü fiyatıyla kaydedilir (mağazanın
/// seçtiği yol: StorefrontWidget.ProductAlertChannel).
/// </summary>
public interface IStorefrontPriceAlertService
{
    /// <summary>Mağaza bu özelliği açmış ve haber gidebiliyor mu (e-posta yolu açık ya da SMS terminali seçili).</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>Ürünün güncel fiyatını gösteren kart; ürün stokta değilse null ("gelince haber ver" önerilir).</summary>
    StorefrontPriceAlertCard? CreateCard(StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product);

    /// <summary>
    /// Ziyaretçinin isteğini kaydeder (kart düğmesi). Numara / adres "gelince haber ver"deki gibi çözülür. Aynı numara / adres aynı
    /// ürünü zaten bekliyorsa yeni kayıt açılmaz, beklenen fiyat bugünküyle güncellenir.
    /// </summary>
    Task<StorefrontActionResult> RegisterAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);
}
