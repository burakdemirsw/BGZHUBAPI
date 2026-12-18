using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// "Ne Zaman Gelir?": ziyaretçinin seçtiği ile bugün sipariş verilirse ürünün en erken ve en geç teslim günü. Tarihi mağazanın
/// yazdığı sürelerden sunucu hesaplar (iş günü, bayramlar sayılmaz); site ve kargo firması sorulmaz. Açıkken müşteri sohbette
/// sorar (asistanın aracı); ürün sayfasındaki düğme ayrıca açılıp kapanır.
/// </summary>
public interface IStorefrontDeliveryEstimateService
{
    /// <summary>Mağaza aracı açmış ve süreleri geçerli; asistan sohbette tarihi hesaplayabilir.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>Araç açık ve ürün sayfasındaki düğmede de dönmesi istenmiş.</summary>
    bool ShowsPageButton(StorefrontWidget widget);

    /// <summary>Bugün verilen siparişin ile tahmini teslimi; il listede yoksa null. Kapalıysa STOREFRONT_269.</summary>
    StorefrontDeliveryEstimate? Estimate(StorefrontWidget widget, string city);

    /// <summary>Ürünün il seçme formu (sohbette il bilinmiyorsa).</summary>
    StorefrontDeliveryFormCard CreateForm(StorefrontWidget widget, StorefrontCatalogProductModel product);

    /// <summary>
    /// Ürün sayfasındaki pencerenin formu: düğme açık ve ürün stokta ise dolu, değilse null. Yalnız ürün dizinine bakılır, site okunmaz.
    /// </summary>
    Task<StorefrontDeliveryFormCard?> FindPageFormAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki pencerede seçilen ile tahmini teslim; sohbete yazılmaz. Ad soyad ya da telefon alınmadıysa STOREFRONT_129,
    /// düğme kapalıysa STOREFRONT_269, il listede yoksa STOREFRONT_270.
    /// </summary>
    Task<StorefrontDeliveryEstimateCard> EstimatePageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, string city, CancellationToken cancellationToken = default);

    /// <summary>
    /// estimate_delivery işlemi. Ürün sayfasındaki düğmeden gelen istekte (IsProductPage) ziyaretçinin isteğini ürünüyle sohbete yazar
    /// ve il formunu gösterir; adı ya da telefonu yoksa STOREFRONT_129. İl verilmezse form, verilirse tahmini teslim kartı döner
    /// (seçilen il ziyaretçinin mesajı olarak yazılır). Kapalıysa STOREFRONT_269, il listede yoksa STOREFRONT_270.
    /// </summary>
    Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);
}
