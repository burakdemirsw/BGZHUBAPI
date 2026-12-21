using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>Sipariş satırının ürünü. Kimlikler Shopify kimliğidir (gid); ürünü mağazadan silinmiş satırda null.</summary>
/// <param name="ProductType">Mağazanın ürüne verdiği tür ("Elbise"); yazılmadıysa null.</param>
public sealed record ShopifyOrderLineProduct(string LineId, string? ProductId, string? VariantId, string? ProductType);

/// <summary>Sitedeki ürünler ve mağazanın para birimi (ISO, "TRY").</summary>
public sealed record ShopifySiteProducts(string CurrencyCode, IReadOnlyList<ShopifySiteProduct> Items);

/// <summary>
/// Ürünün sitedeki hâli. Kimlik Shopify kimliğidir (gid). <see cref="IsActive"/>: durumu ACTIVE (taslak ya da arşivde değil).
/// <see cref="Url"/> ürünün Online Store'daki sayfasıdır, ürün orada yayında değilse null. <see cref="ImageUrl"/> ürünün öne
/// çıkan görseli.
/// </summary>
public sealed record ShopifySiteProduct(
    string Id,
    string Title,
    string? ProductType,
    string? Url,
    bool IsActive,
    string? ImageUrl,
    IReadOnlyList<ShopifySiteVariant> Variants)
{
    /// <summary>Durumu ACTIVE ve sitede sayfası var: müşteriye bağlantısı verilebilir.</summary>
    public bool IsOnSale => IsActive && Url is not null;
}

/// <summary>
/// Ürünün varyantı. Fiyatlar mağazanın girdiği satış fiyatıdır (Türkiye'de olağan olarak KDV dahil); <see cref="CompareAtPrice"/>
/// indirimden önceki (üstü çizili) fiyattır. <see cref="Title"/> seçeneklerin adıdır ("M / Siyah"); tek seçenekli üründe null.
/// <see cref="SellsWithoutStock"/>: "stok bitince de sat" açık ya da stoğu takip edilmiyor; adet o zaman anlamsızdır.
/// </summary>
public sealed record ShopifySiteVariant(
    string Id,
    string? Title,
    decimal Price,
    decimal? CompareAtPrice,
    bool IsAvailable,
    int Quantity,
    bool SellsWithoutStock);
