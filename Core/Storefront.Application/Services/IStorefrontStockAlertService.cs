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
    /// Ziyaretçinin isteğini kaydeder (kart düğmesi). Numara oturumdakidir, oturumda yoksa istekten alınır. Aynı numara aynı
    /// varyantı zaten bekliyorsa yeni kayıt açılmaz.
    /// </summary>
    Task<StorefrontActionResult> RegisterAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);
}
