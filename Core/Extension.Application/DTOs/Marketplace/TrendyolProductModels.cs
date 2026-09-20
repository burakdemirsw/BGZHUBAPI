using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol onaylı ürün stok ve fiyat listesi response modeli.
/// </summary>
public sealed class TrendyolProductInventoryResponse
{
    [JsonPropertyName("page")]
    public int? Page { get; set; }

    [JsonPropertyName("size")]
    public int? Size { get; set; }

    [JsonPropertyName("totalPages")]
    public int? TotalPages { get; set; }

    [JsonPropertyName("totalElements")]
    public int? TotalElements { get; set; }

    [JsonPropertyName("nextPageToken")]
    public string? NextPageToken { get; set; }

    [JsonPropertyName("content")]
    public List<TrendyolProductInventory> Content { get; set; } = [];
}

public sealed class TrendyolProductInventory
{
    [JsonPropertyName("contentId")]
    public long? ContentId { get; set; }

    [JsonPropertyName("productMainId")]
    public string? ProductMainId { get; set; }

    [JsonPropertyName("variants")]
    public List<TrendyolProductVariantInventory> Variants { get; set; } = [];
}

public sealed class TrendyolProductVariantInventory
{
    [JsonPropertyName("variantId")]
    public long? VariantId { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("salePrice")]
    public decimal? SalePrice { get; set; }

    [JsonPropertyName("listPrice")]
    public decimal? ListPrice { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("stockCode")]
    public string? StockCode { get; set; }

    // Ürün hiç stok güncellemesi almadıysa Trendyol null döner.
    [JsonPropertyName("stockLastModifiedDate")]
    public long? StockLastModifiedDate { get; set; }
}

/// <summary>
/// Trendyol barkod bazlı ürün temel bilgisi response modeli.
/// </summary>
public sealed class TrendyolProductBaseResponse
{
    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("approved")]
    public bool? IsApproved { get; set; }

    [JsonPropertyName("approvedDate")]
    public long? ApprovedDate { get; set; }

    [JsonPropertyName("archived")]
    public bool? IsArchived { get; set; }

    [JsonPropertyName("listingId")]
    public string? ListingId { get; set; }

    [JsonPropertyName("contentId")]
    public long? ContentId { get; set; }
}

/// <summary>
/// Trendyol stok ve fiyat güncelleme (updatePriceAndInventory) response modeli.
/// </summary>
public sealed class TrendyolBatchRequestResponse
{
    /// <summary>Sonuç getBatchRequestResult ile bu id üzerinden sorgulanır.</summary>
    [JsonPropertyName("batchRequestId")]
    public string? BatchRequestId { get; set; }
}

/// <summary>
/// Trendyol toplu işlem sonucu (getBatchRequestResult) response modeli.
/// Stok/fiyat güncellemesinde batch seviyesinde status dönmez; kalem bazlı status'a bakılır.
/// </summary>
public sealed class TrendyolBatchRequestResult
{
    [JsonPropertyName("batchRequestId")]
    public string? BatchRequestId { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("itemCount")]
    public int? ItemCount { get; set; }

    [JsonPropertyName("failedItemCount")]
    public int? FailedItemCount { get; set; }

    [JsonPropertyName("items")]
    public List<TrendyolBatchRequestItemResult> Items { get; set; } = [];
}

public sealed class TrendyolBatchRequestItemResult
{
    // IN_PROGRESS, SUCCESS, FAILED
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("failureReasons")]
    public List<string> FailureReasons { get; set; } = [];
}
