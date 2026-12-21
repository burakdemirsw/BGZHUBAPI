using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Boyner ürün listesi response modeli.
/// </summary>
public sealed class BoynerProductResponse
{
    [JsonPropertyName("page")]
    public int? Page { get; set; }

    [JsonPropertyName("size")]
    public int? Size { get; set; }

    [JsonPropertyName("totalPages")]
    public int? TotalPages { get; set; }

    [JsonPropertyName("totalElements")]
    public int? TotalElements { get; set; }

    [JsonPropertyName("content")]
    public List<BoynerProduct> Content { get; set; } = [];
}

public sealed class BoynerProduct
{
    /// <summary>Boyner kimliği sayı olarak gönderir; metin gelirse de okunur.</summary>
    [JsonPropertyName("id")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Id { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("stockCode")]
    public string? StockCode { get; set; }

    [JsonPropertyName("productMainId")]
    public string? ProductMainId { get; set; }

    [JsonPropertyName("productContentId")]
    public long? ProductContentId { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("brand")]
    public string? Brand { get; set; }

    [JsonPropertyName("categoryName")]
    public string? CategoryName { get; set; }

    [JsonPropertyName("color")]
    public string? Color { get; set; }

    [JsonPropertyName("size")]
    public string? Size { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("salePrice")]
    public decimal? SalePrice { get; set; }

    [JsonPropertyName("listPrice")]
    public decimal? ListPrice { get; set; }

    [JsonPropertyName("vatRate")]
    public decimal? VatRate { get; set; }

    [JsonPropertyName("currencyType")]
    public string? CurrencyType { get; set; }

    [JsonPropertyName("approved")]
    public bool? IsApproved { get; set; }

    [JsonPropertyName("onSale")]
    public bool? IsOnSale { get; set; }

    [JsonPropertyName("archived")]
    public bool? IsArchived { get; set; }

    [JsonPropertyName("locked")]
    public bool? IsLocked { get; set; }

    [JsonPropertyName("productUrl")]
    public string? ProductUrl { get; set; }

    [JsonPropertyName("createDateTime")]
    public long? CreateDateTime { get; set; }

    [JsonPropertyName("lastUpdateDate")]
    public long? LastUpdateDate { get; set; }

    [JsonPropertyName("images")]
    public List<BoynerProductImage> Images { get; set; } = [];
}

public sealed class BoynerProductImage
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

/// <summary>
/// Asenkron stok/fiyat güncellemesinin kuyruğa alındığını bildiren response.
/// </summary>
public sealed class BoynerBatchRequestResponse
{
    [JsonPropertyName("batchRequestId")]
    public string? BatchRequestId { get; set; }
}

/// <summary>
/// Batch işlem sonucu response modeli.
/// </summary>
public sealed class BoynerBatchRequestResultResponse
{
    [JsonPropertyName("batchRequestId")]
    public string? BatchRequestId { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("itemCount")]
    public int? ItemCount { get; set; }

    [JsonPropertyName("failedItemCount")]
    public int? FailedItemCount { get; set; }

    [JsonPropertyName("creationDate")]
    public long? CreationDate { get; set; }

    [JsonPropertyName("lastModification")]
    public long? LastModification { get; set; }

    [JsonPropertyName("items")]
    public List<BoynerBatchRequestItem> Items { get; set; } = [];
}

public sealed class BoynerBatchRequestItem
{
    [JsonPropertyName("requestItem")]
    public BoynerBatchRequestItemPayload? RequestItem { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("failureReasons")]
    public List<string> FailureReasons { get; set; } = [];
}

public sealed class BoynerBatchRequestItemPayload
{
    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("salePrice")]
    public decimal? SalePrice { get; set; }

    [JsonPropertyName("listPrice")]
    public decimal? ListPrice { get; set; }
}

/// <summary>
/// Barkod veya ürün kodu bazlı stok sorgu sonucu. Ürün kodu tüm varyantları (beden/renk) döndürebilir.
/// </summary>
public sealed record BoynerProductStockResponse(
    string? Barcode,
    string? ProductCode,
    int TotalQuantity,
    IReadOnlyList<BoynerProductStockItem> Items);

/// <summary>
/// Tek varyantın stok ve fiyat bilgisi.
/// </summary>
public sealed record BoynerProductStockItem(
    string? Barcode,
    string? StockCode,
    string? ProductMainId,
    string? Title,
    string? Color,
    string? Size,
    int Quantity,
    decimal? SalePrice,
    decimal? ListPrice,
    bool IsOnSale);

/// <summary>
/// Barkod, ürün kodu veya tarih aralığı ile çekilen ürünler. IsTruncated true ise sayfa sınırına
/// ulaşılmıştır; kalan ürünler daha dar bir tarih aralığıyla çekilmelidir.
/// </summary>
public sealed record BoynerProductInfoResponse(
    string? Barcode,
    string? ProductCode,
    DateTime? StartDate,
    DateTime? EndDate,
    int TotalElements,
    bool IsTruncated,
    IReadOnlyList<BoynerProduct> Products);
