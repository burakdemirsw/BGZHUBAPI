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
/// Trendyol onaylı ürün içerik listesi (filterApprovedProducts) response modeli.
/// Her content bir model + renk kırılımıdır; barkodlar variants altındadır.
/// </summary>
public sealed class TrendyolApprovedProductResponse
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
    public List<TrendyolApprovedProduct> Content { get; set; } = [];
}

public sealed class TrendyolApprovedProduct
{
    [JsonPropertyName("contentId")]
    public long? ContentId { get; set; }

    [JsonPropertyName("productMainId")]
    public string? ProductMainId { get; set; }

    [JsonPropertyName("brand")]
    public TrendyolProductReference? Brand { get; set; }

    [JsonPropertyName("category")]
    public TrendyolProductReference? Category { get; set; }

    [JsonPropertyName("creationDate")]
    public long? CreationDate { get; set; }

    [JsonPropertyName("lastModifiedDate")]
    public long? LastModifiedDate { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("images")]
    public List<TrendyolProductImage> Images { get; set; } = [];

    [JsonPropertyName("attributes")]
    public List<TrendyolProductAttribute> Attributes { get; set; } = [];

    [JsonPropertyName("variants")]
    public List<TrendyolApprovedProductVariant> Variants { get; set; } = [];
}

/// <summary>Marka / kategori gibi id + ad çifti.</summary>
public sealed class TrendyolProductReference
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public sealed class TrendyolProductImage
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}

/// <summary>
/// Content veya varyant özelliği. Örnek cevapta tek değer (attributeValue), OpenAPI şemasında
/// content özellikleri için değer listesi (attributeValues) döner; ikisi de karşılanır.
/// </summary>
public sealed class TrendyolProductAttribute
{
    [JsonPropertyName("attributeId")]
    public long? AttributeId { get; set; }

    [JsonPropertyName("attributeName")]
    public string? AttributeName { get; set; }

    [JsonPropertyName("attributeValueId")]
    public long? AttributeValueId { get; set; }

    [JsonPropertyName("attributeValue")]
    public string? AttributeValue { get; set; }

    [JsonPropertyName("attributeValues")]
    public List<TrendyolProductAttributeValue> AttributeValues { get; set; } = [];
}

public sealed class TrendyolProductAttributeValue
{
    [JsonPropertyName("attributeValueId")]
    public long? AttributeValueId { get; set; }

    [JsonPropertyName("attributeValue")]
    public string? AttributeValue { get; set; }
}

public sealed class TrendyolApprovedProductVariant
{
    [JsonPropertyName("variantId")]
    public long? VariantId { get; set; }

    [JsonPropertyName("supplierId")]
    public long? SupplierId { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("commission")]
    public decimal? Commission { get; set; }

    [JsonPropertyName("attributes")]
    public List<TrendyolProductAttribute> Attributes { get; set; } = [];

    [JsonPropertyName("productUrl")]
    public string? ProductUrl { get; set; }

    [JsonPropertyName("onSale")]
    public bool? IsOnSale { get; set; }

    [JsonPropertyName("channels")]
    public List<string> Channels { get; set; } = [];

    [JsonPropertyName("stock")]
    public TrendyolVariantStock? Stock { get; set; }

    [JsonPropertyName("price")]
    public TrendyolVariantPrice? Price { get; set; }

    [JsonPropertyName("stockCode")]
    public string? StockCode { get; set; }

    [JsonPropertyName("origin")]
    public string? Origin { get; set; }

    [JsonPropertyName("vatRate")]
    public decimal? VatRate { get; set; }

    [JsonPropertyName("sellerCreatedDate")]
    public long? SellerCreatedDate { get; set; }

    [JsonPropertyName("sellerModifiedDate")]
    public long? SellerModifiedDate { get; set; }

    [JsonPropertyName("locked")]
    public bool? IsLocked { get; set; }

    [JsonPropertyName("lockReason")]
    public string? LockReason { get; set; }

    [JsonPropertyName("archived")]
    public bool? IsArchived { get; set; }

    [JsonPropertyName("blacklisted")]
    public bool? IsBlacklisted { get; set; }

    [JsonPropertyName("hasViolation")]
    public bool? HasViolation { get; set; }
}

public sealed class TrendyolVariantStock
{
    // Stok güncellemesi almamış varyantta quantity dönmez.
    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("lastModifiedDate")]
    public long? LastModifiedDate { get; set; }
}

public sealed class TrendyolVariantPrice
{
    [JsonPropertyName("salePrice")]
    public decimal? SalePrice { get; set; }

    [JsonPropertyName("listPrice")]
    public decimal? ListPrice { get; set; }

    [JsonPropertyName("priceSeenByCustomer")]
    public decimal? PriceSeenByCustomer { get; set; }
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
