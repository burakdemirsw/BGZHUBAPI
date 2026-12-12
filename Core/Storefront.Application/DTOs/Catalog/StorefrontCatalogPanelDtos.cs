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
/// Panel: asistanın bildiği ürünler (ürün dizini). Şirket ve site istekte gelmez, kullanıcının asistan kaydından çözülür.
/// Search: ad, marka, kategori, stok kodu ve barkodda kelime kelime arar. Stock: StorefrontProductStockFilters.
/// </summary>
public record StorefrontProductListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Stock = null,
    string? Category = null,
    string? Brand = null);

/// <summary>Fiyat ve stok son taramadaki değerdir; sohbette ürün gösterilirken siteden canlı okunur.</summary>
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
    DateTime LastSyncedDate);

/// <summary>Süzgeçten bağımsız özet (satıştaki ürünler üzerinden; Passive: satıştan kalkanlar).</summary>
public record StorefrontProductCountsResponse(int All, int InStock, int OutOfStock, int Passive);

/// <summary>
/// Ürün listesi. Status: ürün taramasının durumu; asistan henüz kurulmadıysa null (liste boştur). Categories / Brands:
/// süzgeç seçenekleri.
/// </summary>
public record StorefrontProductListResponse(
    IReadOnlyList<StorefrontProductListItemResponse> Items,
    int TotalCount,
    StorefrontProductCountsResponse Counts,
    StorefrontCatalogStatusResponse? Status,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> Brands);
