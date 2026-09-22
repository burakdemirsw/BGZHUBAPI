using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Shopify ürün listeleme sonucu (cursor tabanlı sayfalama).
/// </summary>
public sealed record ShopifyProductPage(
    IReadOnlyList<ShopifyProduct> Items,
    bool HasNextPage,
    string? EndCursor);

/// <summary>
/// Shopify varyant stok özeti; lokasyon bazlı kırılımla.
/// </summary>
/// <param name="MatchType">Eşleşme türü: "barcode", "product_code" veya "product_code_prefix".</param>
/// <param name="TotalAvailable">Tüm lokasyonlardaki satılabilir stok toplamı.</param>
public sealed record ShopifyStockResponse(
    string VariantId,
    string? ProductId,
    string? ProductTitle,
    string? VariantTitle,
    string? ProductCode,
    string? Barcode,
    string? Price,
    bool IsTracked,
    int TotalAvailable,
    string MatchType,
    IReadOnlyList<ShopifyLocationStockResponse> Locations);

/// <summary>
/// Varyantın tek bir lokasyondaki stok durumu.
/// </summary>
/// <param name="Available">Satılabilir miktar.</param>
/// <param name="OnHand">Depodaki fiziksel miktar.</param>
/// <param name="Committed">Siparişe ayrılmış, henüz gönderilmemiş miktar.</param>
/// <param name="Incoming">Yolda olan (gelecek) miktar.</param>
public sealed record ShopifyLocationStockResponse(
    string? LocationId,
    string? LocationName,
    int Available,
    int OnHand,
    int Committed,
    int Incoming);

/// <summary>
/// Shopify GraphQL "nodes" bağlantı yapısı.
/// </summary>
public sealed record ShopifyNodes<T>
{
    [JsonPropertyName("nodes")]
    public List<T>? Nodes { get; init; }

    [JsonPropertyName("pageInfo")]
    public ShopifyPageInfo? PageInfo { get; init; }
}

public sealed record ShopifyProduct
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("handle")]
    public string? Handle { get; init; }

    [JsonPropertyName("status")]
    public string? Status { get; init; }

    [JsonPropertyName("vendor")]
    public string? Vendor { get; init; }

    [JsonPropertyName("productType")]
    public string? ProductType { get; init; }

    [JsonPropertyName("tags")]
    public List<string>? Tags { get; init; }

    [JsonPropertyName("totalInventory")]
    public int? TotalInventory { get; init; }

    [JsonPropertyName("onlineStoreUrl")]
    public string? OnlineStoreUrl { get; init; }

    [JsonPropertyName("priceRangeV2")]
    public ShopifyPriceRange? PriceRange { get; init; }

    /// <summary>Düz metin açıklama; yalnızca detaylı ürün sorgularında doldurulur.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; init; }

    [JsonPropertyName("updatedAt")]
    public string? UpdatedAt { get; init; }

    /// <summary>Ürünün vitrin görseli; yalnızca detaylı ürün sorgularında doldurulur.</summary>
    [JsonPropertyName("featuredMedia")]
    public ShopifyFeaturedMedia? FeaturedMedia { get; init; }

    [JsonPropertyName("variants")]
    public ShopifyNodes<ShopifyProductVariant>? Variants { get; init; }
}

public sealed record ShopifyFeaturedMedia
{
    [JsonPropertyName("preview")]
    public ShopifyMediaPreview? Preview { get; init; }
}

public sealed record ShopifyMediaPreview
{
    [JsonPropertyName("image")]
    public ShopifyImage? Image { get; init; }
}

public sealed record ShopifyImage
{
    [JsonPropertyName("url")]
    public string? Url { get; init; }
}

/// <summary>
/// Varyantın seçenek değeri (örn. Renk: Siyah, Beden: M). Tek varyantlı üründe Shopify "Title: Default Title" döner.
/// </summary>
public sealed record ShopifySelectedOption
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("value")]
    public string? Value { get; init; }
}

public sealed record ShopifyPriceRange
{
    [JsonPropertyName("minVariantPrice")]
    public ShopifyMoney? MinVariantPrice { get; init; }

    [JsonPropertyName("maxVariantPrice")]
    public ShopifyMoney? MaxVariantPrice { get; init; }
}

public sealed record ShopifyProductVariant
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    [JsonPropertyName("sku")]
    public string? Sku { get; init; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; init; }

    [JsonPropertyName("price")]
    public string? Price { get; init; }

    /// <summary>İndirim öncesi liste fiyatı; yalnızca detaylı ürün sorgularında doldurulur.</summary>
    [JsonPropertyName("compareAtPrice")]
    public string? CompareAtPrice { get; init; }

    /// <summary>Renk/beden gibi seçenek değerleri; yalnızca detaylı ürün sorgularında doldurulur.</summary>
    [JsonPropertyName("selectedOptions")]
    public List<ShopifySelectedOption>? SelectedOptions { get; init; }

    /// <summary>Tüm lokasyonlardaki toplam satılabilir stok.</summary>
    [JsonPropertyName("inventoryQuantity")]
    public int? InventoryQuantity { get; init; }

    [JsonPropertyName("product")]
    public ShopifyVariantProduct? Product { get; init; }

    /// <summary>Sadece stok sorgusunda doldurulur (lokasyon bazlı kırılım).</summary>
    [JsonPropertyName("inventoryItem")]
    public ShopifyInventoryItem? InventoryItem { get; init; }
}

public sealed record ShopifyVariantProduct
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("handle")]
    public string? Handle { get; init; }
}

public sealed record ShopifyInventoryItem
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("tracked")]
    public bool? IsTracked { get; init; }

    [JsonPropertyName("inventoryLevels")]
    public ShopifyNodes<ShopifyInventoryLevel>? InventoryLevels { get; init; }
}

public sealed record ShopifyInventoryLevel
{
    [JsonPropertyName("location")]
    public ShopifyLocation? Location { get; init; }

    [JsonPropertyName("quantities")]
    public List<ShopifyInventoryQuantity>? Quantities { get; init; }
}

public sealed record ShopifyLocation
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}

/// <summary>
/// Stok durumu miktarı. Name: available, on_hand, committed, incoming.
/// </summary>
public sealed record ShopifyInventoryQuantity
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; init; }
}
