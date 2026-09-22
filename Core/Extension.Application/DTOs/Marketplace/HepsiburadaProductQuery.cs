using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada katalog ürün sorgu parametreleri.
/// </summary>
public sealed record HepsiburadaProductQuery(
    string? Barcode = null,
    string? MerchantSku = null,
    string? HepsiburadaSku = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Hepsiburada ürün kodu sorgusu. Kod "HB" ile başlıyorsa Hepsiburada SKU, aksi halde satıcı SKU (merchantSku) sayılır.
/// </summary>
public sealed record HepsiburadaProductCodeQuery(string? ProductCode = null);

/// <summary>
/// Hepsiburada tarih bazlı ürün sorgusu. Katalog API'si tarih filtresi sunmadığı için aralıktaki OMS siparişleri
/// 24 saatlik pencerelerle taranır ve sipariş alan ürünlerin katalog bilgisi döner (en fazla 31 gün).
/// </summary>
/// <param name="Page">0 tabanlı sayfa; sayfalama bulunan farklı ürünler üzerinde yapılır.</param>
/// <param name="Size">Sayfa boyutu (1-100); her ürün için bir katalog isteği atılır.</param>
public sealed record HepsiburadaProductDateRangeQuery(
    DateTime StartDate,
    DateTime EndDate,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Hepsiburada listing (stok/fiyat) sorgu parametreleri. SKU listeleri virgülle birleştirilerek gönderilir.
/// </summary>
public sealed record HepsiburadaListingQuery(
    IReadOnlyList<string>? MerchantSkus = null,
    IReadOnlyList<string>? HepsiburadaSkus = null,
    int Offset = 0,
    int Limit = 50);

/// <summary>
/// Hepsiburada stok sorgu parametreleri. Barcode veya ProductCode alanlarından en az biri zorunludur;
/// ikisi birden verilirse daha spesifik olan Barcode kullanılır. ProductCode "HB" ile başlıyorsa
/// Hepsiburada SKU, aksi halde satıcı SKU (merchantSku) olarak değerlendirilir.
/// </summary>
public sealed record HepsiburadaProductStockQuery(string? Barcode = null, string? ProductCode = null);

/// <summary>
/// Hepsiburada stok güncelleme isteği.
/// </summary>
public sealed record HepsiburadaStockUpdateRequest(IReadOnlyList<HepsiburadaStockUpdateItem> Items);

/// <summary>
/// Stok güncelleme satırı. Barcode veya MerchantSku alanlarından en az biri zorunludur;
/// sadece barkod verilirse satıcı SKU katalogdan çözülür.
/// </summary>
public sealed record HepsiburadaStockUpdateItem(
    int AvailableStock,
    string? Barcode = null,
    string? MerchantSku = null);

/// <summary>
/// Hepsiburada stok yükleme sonucu sorgusu.
/// </summary>
public sealed record HepsiburadaUploadResultQuery(string? UploadId = null);
