using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Müşterinin sipariş sayfasındaki kampanya şeridi ve önerilen ürünler (Ayarlar → Kampanya ve Öneri). Kaydı olmayan
/// şirkette ikisi de kapalıdır (<see cref="Default"/>).
/// </summary>
/// <param name="BannerEndDate">Şeridin göründüğü son gün (Türkiye günü, dahil); boşsa süresiz.</param>
/// <param name="ProductsTitle">Ürünlerin üstündeki başlık; boşsa sayfanın kendi metni yazar.</param>
/// <param name="ProductSource">related / discounted / newest (Extension <c>OrderRecommendationSources</c>).</param>
public sealed record WmsOrderTrackingPromotionDto(
    bool IsBannerEnabled,
    string? BannerTitle,
    string? BannerText,
    string? BannerButtonText,
    string? BannerUrl,
    string? BannerImageUrl,
    DateOnly? BannerEndDate,
    bool IsProductsEnabled,
    string? ProductsTitle,
    string ProductSource)
{
    public static WmsOrderTrackingPromotionDto Default =>
        new(false, null, null, null, null, null, null, false, null, "related");
}

/// <summary>Sipariş sayfasının kampanya şeridi; açık değilse ya da süresi dolduysa null gelir.</summary>
public sealed record WmsOrderTrackingBannerResponse(
    string? Title,
    string? Text,
    string? ButtonText,
    string? Url,
    string? ImageUrl);

public sealed record WmsOrderTrackingPromotedProductResponse(
    string Name,
    string Url,
    string ImageUrl,
    decimal Price,
    decimal? ListPrice,
    string CurrencyCode);

/// <summary>Müşterinin sipariş sayfasında gösterilecekler; gösterilecek bir şey yoksa Banner null, Products boştur.</summary>
public sealed record WmsOrderTrackingPromotionsResponse(
    WmsOrderTrackingBannerResponse? Banner,
    string? ProductsTitle,
    IReadOnlyList<WmsOrderTrackingPromotedProductResponse> Products);
