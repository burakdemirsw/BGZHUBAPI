using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol onaylı ürün stok ve fiyat listeleme parametreleri (Ürün Filtreleme – Onaylı Ürün V2 Stok ve Fiyat).
/// Filtre verilmezse tüm onaylı ürünler sayfalı döner.
/// </summary>
/// <param name="Barcode">Varyant barkodu; tek varyantın stoğunu döner.</param>
/// <param name="Barcodes">Virgülle ayrılmış barkod listesi (en fazla 50).</param>
/// <param name="ProductCode">Ürün (model) kodu; Trendyol'daki productMainId alanına karşılık gelir ve tüm varyantları döner.</param>
/// <param name="StockCode">Satıcı stok kodu.</param>
/// <param name="ContentId">Trendyol içerik (ürün) id değeri.</param>
/// <param name="Status">archived, blacklisted, locked, onSale, notOnSale.</param>
/// <param name="OrderByDirection">Satıcı oluşturma tarihine göre ASC veya DESC.</param>
/// <param name="NextPageToken">page × size 10.000'i aşan sonuçlar için önceki yanıttaki nextPageToken.</param>
public sealed record TrendyolProductInventoryQuery(
    string? Barcode = null,
    string? Barcodes = null,
    string? ProductCode = null,
    string? StockCode = null,
    string? ContentId = null,
    string? Status = null,
    string? OrderByDirection = null,
    string? NextPageToken = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Trendyol onaylı ürün içerik listeleme parametreleri (Ürün Filtreleme – Onaylı Ürün V2, filterApprovedProducts).
/// Yanıt content bazlıdır: her content (model + renk) altında barkod bazlı varyantlar döner.
/// Filtre verilmezse tüm onaylı ürünler sayfalı döner.
/// </summary>
/// <param name="Barcode">Varyant barkodu; barkodun bağlı olduğu content'i döner.</param>
/// <param name="Barcodes">Virgülle ayrılmış barkod listesi (en fazla 50).</param>
/// <param name="ProductCode">Ürün (model) kodu; Trendyol'daki productMainId alanına karşılık gelir.</param>
/// <param name="StockCode">Satıcı stok kodu.</param>
/// <param name="ContentId">Trendyol içerik (ürün) id değeri.</param>
/// <param name="StartDate">Tarih filtresinin başlangıcı; DateQueryType'taki tarihe uygulanır.</param>
/// <param name="EndDate">Tarih filtresinin bitişi.</param>
/// <param name="DateQueryType">VARIANT_CREATED_DATE (sellerCreatedDate), VARIANT_MODIFIED_DATE (sellerModifiedDate), CONTENT_MODIFIED_DATE (lastModifiedDate).</param>
/// <param name="Status">archived, blacklisted, locked, onSale, notOnSale.</param>
/// <param name="OrderByDirection">Satıcı oluşturma tarihine göre ASC veya DESC.</param>
/// <param name="NextPageToken">page × size 10.000'i aşan sonuçlar için önceki yanıttaki nextPageToken.</param>
public sealed record TrendyolApprovedProductQuery(
    string? Barcode = null,
    string? Barcodes = null,
    string? ProductCode = null,
    string? StockCode = null,
    string? ContentId = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? DateQueryType = null,
    string? Status = null,
    string? OrderByDirection = null,
    string? NextPageToken = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Trendyol ürün temel bilgisi (barkod bazlı) sorgu parametreleri.
/// </summary>
public sealed record TrendyolProductBaseQuery(string? Barcode = null);

/// <summary>
/// Trendyol stok ve fiyat güncelleme isteği (updatePriceAndInventory).
/// En fazla 1000 kalem; aynı istek 15 dakika içinde tekrar gönderilemez.
/// </summary>
public sealed record TrendyolUpdatePriceAndInventoryRequest(IReadOnlyList<TrendyolPriceAndInventoryItem>? Items = null);

/// <summary>
/// Stok ve fiyat güncelleme kalemi. Barcode zorunludur; Quantity, SalePrice ve ListPrice'tan en az biri verilmelidir.
/// </summary>
/// <param name="Barcode">Güncellenecek varyantın barkodu.</param>
/// <param name="Quantity">Satılabilir stok adedi (0-20.000).</param>
/// <param name="SalePrice">Satış fiyatı (TSF); ListPrice'tan büyük olamaz.</param>
/// <param name="ListPrice">Liste fiyatı (PSF); üstü çizili gösterilen fiyat.</param>
public sealed record TrendyolPriceAndInventoryItem(
    string? Barcode = null,
    int? Quantity = null,
    decimal? SalePrice = null,
    decimal? ListPrice = null);

/// <summary>
/// Trendyol toplu işlem sonucu sorgusu (getBatchRequestResult). Sonuçlar işlemden sonra 4 saat görüntülenebilir.
/// </summary>
public sealed record TrendyolBatchRequestQuery(string? BatchRequestId = null);
