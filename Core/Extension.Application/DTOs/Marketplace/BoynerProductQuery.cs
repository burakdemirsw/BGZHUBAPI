using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Boyner ürün listeleme sorgu parametreleri.
/// </summary>
public sealed record BoynerProductQuery(
    string? Barcode = null,
    string? StockCode = null,
    string? ProductMainId = null,
    bool? IsApproved = null,
    bool? IsOnSale = null,
    bool? IsArchived = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Boyner stok/fiyat güncelleme isteği.
/// </summary>
public sealed record BoynerPriceAndInventoryRequest(IReadOnlyList<BoynerPriceAndInventoryItem> Items);

/// <summary>
/// Barkod bazlı stok/fiyat güncelleme satırı. Fiyat alanları boş bırakılırsa sadece stok güncellenir.
/// </summary>
public sealed record BoynerPriceAndInventoryItem(
    string Barcode,
    int Quantity,
    decimal? SalePrice = null,
    decimal? ListPrice = null);

/// <summary>
/// Boyner batch işlem sonucu sorgu parametreleri.
/// </summary>
public sealed record BoynerBatchRequestQuery(string? BatchRequestId = null);

/// <summary>
/// Boyner stok sorgu parametreleri. Barcode veya ProductCode alanlarından en az biri zorunludur;
/// ikisi birden verilirse daha spesifik olan Barcode kullanılır.
/// </summary>
public sealed record BoynerProductStockQuery(string? Barcode = null, string? ProductCode = null);
