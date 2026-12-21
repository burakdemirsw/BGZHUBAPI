using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Catalog;

/// <summary>Ürün listesinin stok süzgeci.</summary>
public static class StorefrontProductStockFilters
{
    /// <summary>Satışta ve stokta.</summary>
    public const string InStock = "in_stock";
    /// <summary>Satışta ama stoğu bitmiş.</summary>
    public const string OutOfStock = "out_of_stock";
    /// <summary>Sitede satıştan kalkmış (asistan önermez).</summary>
    public const string Passive = "passive";
}

/// <summary>
/// Satıştaki ürünün resimle aramadaki durumu (Ürünler ekranında satır ve süzgeç). Ürünün bir görseli taranınca ürün
/// fotoğrafla bulunur; satıştan kalkan ürün taranmaz.
/// </summary>
public static class StorefrontProductImageStates
{
    /// <summary>En az bir görseli tarandı: ziyaretçi fotoğraf gönderince ürün bulunur.</summary>
    public const string Indexed = "indexed";
    /// <summary>Hiçbir görseli henüz taranmadı; görselleri sırada (ya da yeniden denenecek).</summary>
    public const string Pending = "pending";
    /// <summary>Görselleri defalarca denenip açılamadı.</summary>
    public const string Failed = "failed";
    /// <summary>Taranacak görseli yok.</summary>
    public const string None = "none";
}

/// <summary>
/// Panel: asistanın bildiği ürünler (ürün dizini). Şirket ve site istekte gelmez, kullanıcının asistan kaydından çözülür.
/// Search: ad, marka, kategori, stok kodu ve barkodda kelime kelime arar. Stock: StorefrontProductStockFilters.
/// ImageState: StorefrontProductImageStates; yalnız satıştaki ürünleri süzer, resimle arama kapalıysa yok sayılır.
/// </summary>
public record StorefrontProductListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Stock = null,
    string? Category = null,
    string? Brand = null,
    string? ImageState = null);

/// <summary>
/// Ürünün görsel taraması. State: StorefrontProductImageStates. ImageCount: ürünün taranacak görselleri; IndexedCount:
/// bunlardan taranan.
/// </summary>
public record StorefrontProductImageScanResponse(string State, int ImageCount, int IndexedCount);

/// <summary>
/// Fiyat ve stok son taramadaki değerdir; sohbette ürün gösterilirken siteden canlı okunur. ImageScan: görsellerin resimle
/// arama için taranma durumu; resimle arama kapalıysa ya da ürün satışta değilse null.
/// </summary>
public record StorefrontProductListItemResponse(
    Guid Id,
    string ExternalProductId,
    string Name,
    string? Brand,
    string? Category,
    string? ProductUrl,
    string? ImageUrl,
    decimal? MinPrice,
    string? CurrencyCode,
    decimal TotalStock,
    bool IsActive,
    DateTime LastSyncedDate,
    StorefrontProductImageScanResponse? ImageScan = null);

/// <summary>Süzgeçten bağımsız özet (satıştaki ürünler üzerinden; Passive: satıştan kalkanlar).</summary>
public record StorefrontProductCountsResponse(int All, int InStock, int OutOfStock, int Passive);

/// <summary>Satıştaki ürünlerin resimle aramadaki durumlarına göre sayısı (süzgeçten bağımsız).</summary>
public record StorefrontProductImageCountsResponse(int Indexed, int Pending, int Failed, int None);

/// <summary>
/// Ürün listesi. Status: ürün taramasının durumu; asistan henüz kurulmadıysa null (liste boştur). Categories / Brands:
/// süzgeç seçenekleri. ImageCounts: resimle arama durumlarının ürün sayısı; resimle arama kapalıysa null.
/// </summary>
public record StorefrontProductListResponse(
    IReadOnlyList<StorefrontProductListItemResponse> Items,
    int TotalCount,
    StorefrontProductCountsResponse Counts,
    StorefrontCatalogStatusResponse? Status,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Brands,
    StorefrontProductImageCountsResponse? ImageCounts = null);
