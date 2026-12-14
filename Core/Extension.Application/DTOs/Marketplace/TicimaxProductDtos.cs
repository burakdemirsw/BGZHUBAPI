using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ticimax ürün select sorgu parametreleri. Tüm filtreler opsiyoneldir.
/// </summary>
public sealed record TicimaxProductQuery(
    int? ProductCardId = null,
    string? ProductCode = null,
    string? Barcode = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 20,
    int? CategoryId = null,
    bool? IsDiscounted = null);

/// <summary>
/// Ürün kodu (varyasyon stok kodu) ile ürün kartı sorgusu.
/// </summary>
public sealed record TicimaxProductCodeQuery(string ProductCode);

/// <summary>
/// Barkod ile ürün kartı sorgusu.
/// </summary>
public sealed record TicimaxProductBarcodeQuery(string Barcode);

/// <summary>
/// Tarih filtresinin uygulanacağı ürün alanı.
/// </summary>
public enum TicimaxProductDateField
{
    /// <summary>Ürün kartının son düzenlenme tarihi (değişen ürünleri çekmek için).</summary>
    Modified = 0,

    /// <summary>Ürün kartının eklenme tarihi (yeni ürünleri çekmek için).</summary>
    Created = 1,

    /// <summary>Varyasyon stoğunun son güncellenme tarihi.</summary>
    StockUpdated = 2
}

/// <summary>
/// Tarih aralığına göre ürün kartı sorgusu. Sayfa boyutu en fazla 100'dür.
/// </summary>
public sealed record TicimaxProductDateRangeQuery(
    DateTime StartDate,
    DateTime EndDate,
    TicimaxProductDateField DateField = TicimaxProductDateField.Modified,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 100);

/// <summary>
/// Ticimax stok sorgusu. Stok genelde barkod veya ürün (stok) kodu ile sorulur; en az biri zorunludur.
/// </summary>
public sealed record TicimaxStockQuery(
    string? Barcode = null,
    string? ProductCode = null)
{
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Barcode) || !string.IsNullOrWhiteSpace(ProductCode);
}

/// <summary>
/// Barkod / ürün kodu ile bulunan ürünün stok özeti.
/// </summary>
public sealed record TicimaxProductStockResponse(
    int ProductCardId,
    string? ProductName,
    string? Brand,
    bool IsActive,
    double TotalStock,
    List<TicimaxVariantStockResponse> Variants);

/// <summary>
/// Varyasyon stok bilgisi. <c>IsMatched</c> aranan barkod/koda birebir uyan varyasyonu işaretler;
/// diğer varyasyonlar alternatif beden/renk önerisi için döner.
/// </summary>
public sealed record TicimaxVariantStockResponse(
    int VariantId,
    string? ProductCode,
    string? Barcode,
    double StockQuantity,
    bool IsInStock,
    bool IsMatched,
    double SalePrice,
    double DiscountedPrice,
    string? Currency,
    bool IsActive,
    List<TicimaxVariantAttributeResponse> Attributes);

/// <summary>
/// Ticimax ürün kartı özeti. <c>Description</c> sitedeki ürün açıklamasıdır (HTML); uzun olduğundan JSON'a yazılmaz
/// (panel uçları ve AI Sohbet araçları şişmez), yalnız kod içinden okunur.
/// </summary>
public sealed record TicimaxProductResponse(
    int Id,
    string? Name,
    string? Brand,
    string? MainCategory,
    bool IsActive,
    double TotalStock,
    string? Url,
    DateTime CreatedDate,
    List<string> Images,
    List<TicimaxVariantResponse> Variants,
    [property: JsonIgnore] string? Description = null,
    [property: JsonIgnore] int MainCategoryId = 0);

/// <summary>
/// Ticimax varyasyon (stok kalemi) bilgisi.
/// </summary>
public sealed record TicimaxVariantResponse(
    int Id,
    int ProductCardId,
    string? StockCode,
    string? Barcode,
    double StockQuantity,
    DateTime StockUpdatedDate,
    double SalePrice,
    double DiscountedPrice,
    double MarketPrice,
    bool IsVatIncluded,
    double VatRate,
    string? Currency,
    bool IsActive,
    List<TicimaxVariantAttributeResponse> Attributes,
    List<string> Barcodes,
    string? ImageUrl);

/// <summary>
/// Varyasyon özelliği (örn. Renk: Siyah, Beden: M). <c>Type</c> Ticimax varyasyon türüdür
/// (Renk, Beden, Cinsiyet ...); özelliğin renk mi beden mi olduğu adından değil bu alandan anlaşılır.
/// </summary>
public sealed record TicimaxVariantAttributeResponse(string? Name, string? Value, string? Type = null);
