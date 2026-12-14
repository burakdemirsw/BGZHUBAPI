using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>Müşterinin sipariş sayfasında önerilecek ürünlerin nereden seçileceği (dbo.WmsOrderTrackingPromotions.ProductSource).</summary>
public static class OrderRecommendationSources
{
    /// <summary>Siparişteki ürünlerin kategorisinden, siparişte olmayanlar.</summary>
    public const string Related = "related";

    /// <summary>İndirimdeki ürünler.</summary>
    public const string Discounted = "discounted";

    /// <summary>Siteye en son eklenen ürünler.</summary>
    public const string Newest = "newest";

    public static readonly IReadOnlyList<string> All = [Related, Discounted, Newest];
}

/// <param name="OrderNumber">Sayfadaki sipariş; içindeki ürünler önerilmez.</param>
/// <param name="Source"><see cref="OrderRecommendationSources"/></param>
public sealed record OrderRecommendationQuery(string OrderNumber, string Source, int Limit);

/// <summary>Önerilen ürün. Fiyatlar KDV dahildir; <c>ListPrice</c> indirim varsa üstü çizili gösterilen fiyattır.</summary>
public sealed record OrderRecommendedProduct(
    string Name,
    string Url,
    string ImageUrl,
    decimal Price,
    decimal? ListPrice,
    string CurrencyCode);
