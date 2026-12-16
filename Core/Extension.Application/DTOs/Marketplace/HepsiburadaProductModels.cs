using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada katalog ürün listesi response modeli.
/// </summary>
public sealed class HepsiburadaCatalogProductResponse
{
    [JsonPropertyName("totalElements")]
    public int? TotalElements { get; set; }

    [JsonPropertyName("totalPages")]
    public int? TotalPages { get; set; }

    [JsonPropertyName("number")]
    public int? Page { get; set; }

    [JsonPropertyName("numberOfElements")]
    public int? NumberOfElements { get; set; }

    [JsonPropertyName("data")]
    public List<HepsiburadaCatalogProduct> Data { get; set; } = [];
}

public sealed class HepsiburadaCatalogProduct
{
    [JsonPropertyName("merchantSku")]
    public string? MerchantSku { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("hbSku")]
    public string? HepsiburadaSku { get; set; }

    [JsonPropertyName("variantGroupId")]
    public string? VariantGroupId { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("brand")]
    public string? Brand { get; set; }

    [JsonPropertyName("categoryId")]
    public long? CategoryId { get; set; }

    [JsonPropertyName("categoryName")]
    public string? CategoryName { get; set; }

    /// <summary>Ürün açıklaması (HTML); aynı metin <c>UrunAciklamasi</c> özelliğinde de gelir.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    /// <summary>Hepsiburada fiyatı ve KDV'yi bazı ürünlerde metin olarak döndürür ("20", "%20"); ikisi de esnek okunur.</summary>
    [JsonPropertyName("price")]
    [JsonConverter(typeof(FlexibleDecimalJsonConverter))]
    public decimal? Price { get; set; }

    [JsonPropertyName("tax")]
    [JsonConverter(typeof(FlexibleDecimalJsonConverter))]
    public decimal? Tax { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("images")]
    public List<string> Images { get; set; } = [];

    /// <summary>Ürün kartı özellikleri (ör. marka, garanti süresi).</summary>
    [JsonPropertyName("baseAttributes")]
    public List<HepsiburadaProductAttribute> BaseAttributes { get; set; } = [];

    /// <summary>Varyantı ayıran özellikler (renk, beden, numara ...).</summary>
    [JsonPropertyName("variantTypeAttributes")]
    public List<HepsiburadaProductAttribute> VariantTypeAttributes { get; set; } = [];

    [JsonPropertyName("productAttributes")]
    public List<HepsiburadaProductAttribute> ProductAttributes { get; set; } = [];
}

/// <summary>
/// Katalog ürün özelliği. Değer kategoriye göre sayı veya metin gelebildiği için metin olarak okunur.
/// </summary>
public sealed class HepsiburadaProductAttribute
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("value")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Value { get; set; }

    [JsonPropertyName("mandatory")]
    public bool? IsMandatory { get; set; }
}

/// <summary>
/// Tarih aralığında sipariş alan ürünlerin katalog bilgisi. Katalogda bulunamayan ürünler sipariş satırından
/// (ad, barkod, SKU, renk/beden) doldurulur ve <see cref="HepsiburadaCatalogProduct.Status"/> alanı boş kalır.
/// </summary>
/// <param name="TotalCount">Aralıkta bulunan farklı ürün (satıcı SKU) sayısı.</param>
/// <param name="HasMore">Sonraki sayfada ürün var.</param>
/// <param name="IsScanTruncated">Sipariş taraması istek sınırına takıldı; aralık daraltılmalı.</param>
public sealed record HepsiburadaProductDateRangeResponse(
    DateTime StartDate,
    DateTime EndDate,
    int TotalCount,
    int Page,
    int Size,
    bool HasMore,
    bool IsScanTruncated,
    IReadOnlyList<HepsiburadaCatalogProduct> Products);

/// <summary>
/// Hepsiburada listing (satıştaki ürün) listesi response modeli.
/// </summary>
public sealed class HepsiburadaListingResponse
{
    [JsonPropertyName("totalCount")]
    public int? TotalCount { get; set; }

    [JsonPropertyName("offset")]
    public int? Offset { get; set; }

    [JsonPropertyName("limit")]
    public int? Limit { get; set; }

    [JsonPropertyName("listings")]
    public List<HepsiburadaListing> Listings { get; set; } = [];
}

public sealed class HepsiburadaListing
{
    [JsonPropertyName("uniqueIdentifier")]
    public string? UniqueIdentifier { get; set; }

    [JsonPropertyName("hepsiburadaSku")]
    public string? HepsiburadaSku { get; set; }

    [JsonPropertyName("merchantSku")]
    public string? MerchantSku { get; set; }

    /// <summary>Hepsiburada ürün numarası (HBC…); aynı ürün sayfasındaki seçeneklerde (bedenler) ortaktır.</summary>
    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("availableStock")]
    public int? AvailableStock { get; set; }

    [JsonPropertyName("dispatchTime")]
    public int? DispatchTime { get; set; }

    [JsonPropertyName("maximumPurchasableQuantity")]
    public int? MaximumPurchasableQuantity { get; set; }

    [JsonPropertyName("isSalable")]
    public bool? IsSalable { get; set; }

    [JsonPropertyName("isLocked")]
    public bool? IsLocked { get; set; }

    [JsonPropertyName("isSuspended")]
    public bool? IsSuspended { get; set; }

    [JsonPropertyName("isFrozen")]
    public bool? IsFrozen { get; set; }
}

/// <summary>
/// Asenkron stok güncellemesinin kuyruğa alındığını bildiren response; Id ile sonuç sorgulanır.
/// </summary>
public sealed class HepsiburadaUploadResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

/// <summary>
/// Stok güncelleme sonucu. Hata detaylarının şeması dokümante edilmediği için ham olarak taşınır.
/// </summary>
public sealed class HepsiburadaUploadResultResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("total")]
    public int? Total { get; set; }

    [JsonPropertyName("errors")]
    public List<JsonElement> Errors { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}

/// <summary>
/// Barkod veya ürün kodu bazlı stok sorgu sonucu.
/// </summary>
public sealed record HepsiburadaProductStockResponse(
    string? Barcode,
    string? ProductCode,
    int TotalQuantity,
    IReadOnlyList<HepsiburadaProductStockItem> Items);

/// <summary>
/// Tek listing'in stok ve fiyat bilgisi; barkod ve ürün adı katalogdan zenginleştirilir.
/// </summary>
public sealed record HepsiburadaProductStockItem(
    string? Barcode,
    string? MerchantSku,
    string? HepsiburadaSku,
    string? ProductName,
    int AvailableStock,
    decimal? Price,
    int? DispatchTime,
    bool IsSalable,
    bool IsLocked);
