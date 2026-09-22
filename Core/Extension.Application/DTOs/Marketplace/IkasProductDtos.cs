using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İkas ürün select sorgu parametreleri. Tüm filtreler opsiyoneldir; hiçbiri verilmezse ürünler sayfalı listelenir.
/// </summary>
public sealed record IkasProductQuery(
    string? Search = null,
    string? Sku = null,
    string? Barcode = null,
    string? ProductId = null,
    int Page = 1,
    int Limit = 20);

/// <summary>
/// İkas ürünlerini ürün kodu (varyant SKU) listesiyle getirme sorgusu. Kodlar birebir eşleşir.
/// </summary>
public sealed record IkasProductsBySkuQuery(List<string>? Skus = null);

/// <summary>
/// İkas ürünlerini barkod listesiyle getirme sorgusu. Barkodlar birebir eşleşir.
/// </summary>
public sealed record IkasProductsByBarcodeQuery(List<string>? Barcodes = null);

/// <summary>
/// İkas ürünlerini son güncellenme tarihine (updatedAt) göre sayfalı getirme sorgusu.
/// Tarihlerden en az biri zorunludur; en son güncellenen ürün önce gelir.
/// </summary>
public sealed record IkasProductsByDateQuery(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 1,
    int Limit = 50);

/// <summary>
/// Tarih bazlı ürün sorgusunun sayfası. HasNext true ise Page + 1 ile devam edilir.
/// </summary>
public sealed record IkasProductPage(
    List<IkasProductDetailResponse> Products,
    bool HasNext,
    int Page,
    int Limit);

/// <summary>
/// İkas stok sorgu parametreleri. Codes veya MaxStockCount alanlarından en az biri zorunludur.
/// </summary>
/// <param name="Codes">Barkod veya ürün kodu (SKU) listesi; her kod iki alanda da aranır.</param>
/// <param name="StockLocationId">Verilirse stoklar yalnızca bu depo için hesaplanır.</param>
/// <param name="MaxStockCount">Verilirse yalnızca toplam stoğu bu değere eşit veya altında olan varyantlar döner (kritik stok).</param>
public sealed record IkasStockQuery(
    List<string>? Codes = null,
    string? StockLocationId = null,
    decimal? MaxStockCount = null,
    int Limit = 50);

/// <summary>
/// Tek bir barkod veya ürün kodu için İkas stok sorgusu.
/// </summary>
public sealed record IkasStockByCodeQuery(string? Code = null, string? StockLocationId = null);

/// <summary>
/// Varyant bazlı stok bilgisi; ürün adı, kodlar ve depo dağılımıyla birlikte.
/// </summary>
/// <param name="VariantName">Varyant değerlerinin okunur hali (örn. "Renk: Kırmızı / Beden: M").</param>
public sealed record IkasVariantStockResponse(
    string ProductId,
    string ProductName,
    string VariantId,
    string? Sku,
    List<string> Barcodes,
    string? VariantName,
    bool IsActive,
    bool SellIfOutOfStock,
    decimal TotalStock,
    List<IkasStockResponse> Stocks);

/// <summary>
/// İkas ürün özeti.
/// </summary>
public sealed record IkasProductDetailResponse(
    string Id,
    string Name,
    string? Type,
    string? Brand,
    List<string> Categories,
    List<string> Tags,
    decimal TotalStock,
    List<IkasVariantResponse> Variants,
    DateTime? CreatedAt = null,
    DateTime? UpdatedAt = null);

/// <summary>
/// İkas varyant bilgisi; fiyat, depo bazlı stok ve varyant değerleri (örn. Renk: Kırmızı) ile.
/// </summary>
public sealed record IkasVariantResponse(
    string Id,
    string? Sku,
    List<string> Barcodes,
    bool IsActive,
    bool SellIfOutOfStock,
    decimal? SellPrice,
    decimal? DiscountPrice,
    decimal? BuyPrice,
    string? Currency,
    decimal TotalStock,
    List<IkasVariantValueResponse> VariantValues,
    List<IkasStockResponse> Stocks,
    List<string> ImageIds);

/// <summary>
/// Varyant değeri (örn. Name: Renk, Value: Kırmızı).
/// </summary>
public sealed record IkasVariantValueResponse(string? Name, string? Value);

/// <summary>
/// Varyantın tek bir depodaki stok kaydı.
/// </summary>
public sealed record IkasStockResponse(
    string StockLocationId,
    string? StockLocationName,
    decimal StockCount);

/// <summary>
/// İkas stok lokasyonu (depo/mağaza).
/// </summary>
public sealed record IkasStockLocationResponse(string Id, string Name, string? Type);

/// <summary>
/// İkas stok güncelleme isteği. Stok sayısı mutlak değer olarak yazılır (artış/azalış değil).
/// </summary>
public sealed record UpdateIkasStockRequest(List<UpdateIkasStockItem> Items);

/// <summary>
/// Tek varyant/depo stok güncelleme satırı.
/// </summary>
public sealed record UpdateIkasStockItem(
    string ProductId,
    string VariantId,
    string StockLocationId,
    decimal StockCount);

/// <summary>
/// İkas varyant fiyat güncelleme isteği. PriceListId boşsa varsayılan fiyat listesi güncellenir.
/// </summary>
public sealed record UpdateIkasVariantPricesRequest(
    List<UpdateIkasVariantPriceItem> Items,
    string? PriceListId = null);

/// <summary>
/// Tek varyant fiyat güncelleme satırı.
/// </summary>
public sealed record UpdateIkasVariantPriceItem(
    string ProductId,
    string VariantId,
    decimal SellPrice,
    decimal? DiscountPrice = null,
    decimal? BuyPrice = null,
    string? Currency = null);
