using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Beymen ürün listesi (GET /products) response modeli. Beymen'de her ürün tek bir varyanttır
/// (barkod + renk + beden); aynı modelin varyantları <c>modelCode</c> ile gruplanır.
/// </summary>
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class BeymenProductListResponse
{
    [JsonPropertyName("items")]
    public List<BeymenCatalogProduct> Items { get; set; } = [];

    [JsonPropertyName("page")]
    public int? Page { get; set; }

    [JsonPropertyName("itemsPerPage")]
    public int? ItemsPerPage { get; set; }

    [JsonPropertyName("pageCount")]
    public int? PageCount { get; set; }

    [JsonPropertyName("total")]
    public int? Total { get; set; }
}

/// <summary>
/// Beymen ürün kartı (katalog). Sipariş satırındaki <see cref="BeymenProduct"/>'tan farklı olarak fiyat, stok ve durum taşır.
/// </summary>
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class BeymenCatalogProduct
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("externalId")]
    public string? ExternalId { get; set; }

    [JsonPropertyName("merchantId")]
    public string? MerchantId { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("modelCode")]
    public string? ModelCode { get; set; }

    [JsonPropertyName("stockCode")]
    public string? StockCode { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("merchantColorCode")]
    public string? MerchantColorCode { get; set; }

    [JsonPropertyName("brand")]
    public BeymenNamedValue? Brand { get; set; }

    [JsonPropertyName("category")]
    public BeymenNamedValue? Category { get; set; }

    [JsonPropertyName("size")]
    public BeymenNamedValue? Size { get; set; }

    [JsonPropertyName("gender")]
    public BeymenNamedValue? Gender { get; set; }

    [JsonPropertyName("platformColor")]
    public BeymenNamedValue? PlatformColor { get; set; }

    [JsonPropertyName("salesPrice")]
    public BeymenPrice? SalesPrice { get; set; }

    [JsonPropertyName("platformSalesPrice")]
    public BeymenPrice? PlatformSalesPrice { get; set; }

    [JsonPropertyName("vatRate")]
    public decimal? VatRate { get; set; }

    [JsonPropertyName("desi")]
    public decimal? Desi { get; set; }

    [JsonPropertyName("stock")]
    public BeymenStock? Stock { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("subStatus")]
    public string? SubStatus { get; set; }

    [JsonPropertyName("images")]
    public List<BeymenProductImage> Images { get; set; } = [];

    [JsonPropertyName("version")]
    public string? Version { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class BeymenPrice
{
    [JsonPropertyName("value")]
    public decimal? Value { get; set; }

    [JsonPropertyName("currency")]
    public string? Currency { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class BeymenStock
{
    [JsonPropertyName("count")]
    public int? Count { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class BeymenProductImage
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("thumbnailPath")]
    public string? ThumbnailPath { get; set; }

    [JsonPropertyName("originalPath")]
    public string? OriginalPath { get; set; }
}

/// <summary>
/// Tarih aralığındaki siparişlerden çözülen ürün kartları.
/// </summary>
/// <param name="ScannedOrderCount">Taranan sipariş (gönderi) sayısı.</param>
/// <param name="HasMore">Sayfa veya model sınırına ulaşıldı; kalan siparişler <paramref name="NextPage"/> ile sorgulanmalı.</param>
/// <param name="NextPage">Taranmamış ilk sipariş sayfası; aralık tamamlandıysa null.</param>
public sealed record BeymenProductDateRangeResponse(
    DateTime StartDate,
    DateTime EndDate,
    int ScannedOrderCount,
    bool HasMore,
    int? NextPage,
    List<BeymenCatalogProduct> Products);
