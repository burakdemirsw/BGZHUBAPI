using System;
using System.Collections.Generic;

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
    int PageSize = 20);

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
/// Ticimax ürün kartı özeti.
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
    List<TicimaxVariantResponse> Variants);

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
    List<TicimaxVariantAttributeResponse> Attributes);

/// <summary>
/// Varyasyon özelliği (örn. Renk: Siyah, Beden: M).
/// </summary>
public sealed record TicimaxVariantAttributeResponse(string? Name, string? Value);
