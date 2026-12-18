using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Ürün sayfasındaki "Kombinini Gör": mağazanın sitesinde tanımladığı kombin, yoksa sitenin siparişlerinde ürünle birlikte
/// alınanlar sohbette ürün kartlarıyla gösterilir.
/// </summary>
public interface IStorefrontCombinationViewService
{
    /// <summary>Mağaza aracı açmış ve kombin ya da birlikte alınan ürünlerden biri açık.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>
    /// Düğmede gösterilsin mi: ürünle birlikte alınan, stoktaki ürün var. Her sayfa açılışında sorulduğu için site okunmaz; yalnız
    /// sitesinde kombini tanımlı olup birlikte alınanı olmayan üründe düğme çıkmaz.
    /// </summary>
    Task<bool> CanOfferAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// show_combination işlemi: ziyaretçinin isteğini ürünüyle sohbete yazar ve önerilen ürünleri gösterir. Adı ya da telefonu yoksa
    /// STOREFRONT_129, kapalıysa STOREFRONT_272, stokta önerilecek ürün yoksa STOREFRONT_273.
    /// </summary>
    Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki pencere (mağaza müşteriyi sohbete aktarmıyorsa): önerilen ürünler; sohbete yazılmaz. SessionId verilirse
    /// sepetteki ürünler önerilmez. Kapalıysa STOREFRONT_272, ürün yoksa STOREFRONT_107, önerilecek ürün yoksa STOREFRONT_273.
    /// </summary>
    Task<StorefrontCombinationCard> FindPageAsync(
        StorefrontWidget widget, Guid? sessionId, string? productId, CancellationToken cancellationToken = default);
}
