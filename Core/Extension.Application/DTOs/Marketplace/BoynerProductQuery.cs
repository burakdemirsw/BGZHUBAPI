using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Boyner ürün listeleme sorgu parametreleri. Tarih filtresi <see cref="DateQueryType"/> ile
/// oluşturma (CREATED_DATE) veya son güncelleme (LAST_MODIFIED_DATE) tarihine uygulanır.
/// </summary>
public sealed record BoynerProductQuery(
    string? Barcode = null,
    string? StockCode = null,
    string? ProductMainId = null,
    bool? IsApproved = null,
    bool? IsOnSale = null,
    bool? IsArchived = null,
    int Page = 0,
    int Size = 50,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? DateQueryType = null);

/// <summary>
/// Boyner ürün bilgisi sorgusu: barkod, ürün kodu (model kodu veya stok kodu) ya da tarih aralığı ile
/// tüm sayfalar gezilerek ürünler döner. En az bir filtre zorunludur; barkod verilirse diğerleri yok sayılır.
/// DateQueryType: CREATED_DATE (varsayılan) veya LAST_MODIFIED_DATE. MaxPages 200'lük sayfa sayısıdır (en fazla 50).
/// </summary>
public sealed record BoynerProductInfoQuery(
    string? Barcode = null,
    string? ProductCode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? DateQueryType = null,
    int? MaxPages = null);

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
