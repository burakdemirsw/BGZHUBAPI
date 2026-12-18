using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Sohbette "gelince haber ver": stokta olmayan varyant için ziyaretçinin numarası kaydedilir.</summary>
public interface IStorefrontStockAlertService
{
    /// <summary>Mağaza bu özelliği açmış ve SMS terminalini seçmiş mi.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>Ürünün stokta olmayan seçeneklerini gösteren kart; hepsi stoktaysa null.</summary>
    StorefrontStockAlertCard? CreateCard(StorefrontWidget widget, StorefrontChatSession session, StorefrontCatalogProductModel product);

    /// <summary>
    /// create_stock_alert işlemi. Ürün sayfasındaki "Gelince Haber Ver"den gelen istekte (IsProductPage) kartı gösterir: ziyaretçinin
    /// adı ya da telefonu yoksa STOREFRONT_129, ürünün bütün seçenekleri stoktaysa STOREFRONT_155 fırlatır. Kartın düğmesinden
    /// gelende isteği kaydeder. Numara oturumdakidir, oturumda yoksa istekten alınır. Aynı numara aynı
    /// varyantı zaten bekliyorsa yeni kayıt açılmaz.
    /// </summary>
    Task<StorefrontActionResult> RegisterAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki pencere (mağaza müşteriyi sohbete aktarmıyorsa): ürünün tükenen seçenekleri; düğme kapalıysa, ürün yoksa ya da
    /// bütün seçenekleri stoktaysa null. Oturum yoksa numara bilinmez, pencere sorar. Sohbete yazılmaz.
    /// </summary>
    Task<StorefrontStockAlertCard?> FindPageFormAsync(
        StorefrontWidget widget, StorefrontChatSession? session, string? productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Penceredeki kayıt: RegisterAsync gibi kaydeder, onay kartını döner; sohbete yazılmaz. Mağaza istiyorsa ad ya da telefon yoksa
    /// STOREFRONT_129, düğme kapalıysa STOREFRONT_154 fırlatır. Numara oturumdakidir, oturumda yoksa phone'dur.
    /// </summary>
    Task<StorefrontStockAlertCard> RegisterPageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, string? variantId, string? phone,
        CancellationToken cancellationToken = default);
}
