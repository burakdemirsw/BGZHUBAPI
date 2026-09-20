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
