using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Application.DTOs.Trendyol;

// ══════════════════════════════════════
//  TRENDYOL PRODUCT DTOs
// ══════════════════════════════════════

/// <summary>
/// Trendyol tarih filtreleme türü.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TrendyolDateQueryType
{
    CREATED_DATE,
    LAST_MODIFIED_DATE
}

/// <summary>
/// Trendyol ürün filtreleme isteği.
/// GET /integration/product/sellers/{sellerId}/products
/// </summary>
public record TrendyolFilterProductsRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    bool? Approved = null,
    string? Barcode = null,
    long? StartDate = null,
    long? EndDate = null,
    int Page = 0,
    int Size = 50,
    TrendyolDateQueryType? DateQueryType = null,
    string? StockCode = null,
    bool? Archived = null,
    string? ProductMainId = null,
    bool? OnSale = null,
    bool? Rejected = null,
    bool? Blacklisted = null,
    List<int>? BrandIds = null,
    double? SpecialConsumptionTax = null);

/// <summary>
/// Trendyol ürün filtreleme sayfalı API yanıtı.
/// </summary>
public record TrendyolProductsPagedResponse(
    long TotalElements,
    int TotalPages,
    int Page,
    int Size,
    List<TrendyolProductDto> Content);

/// <summary>
/// Trendyol ürün bilgisi.
/// </summary>
public record TrendyolProductDto(
    string? Id,
    bool Approved,
    bool Archived,
    long ProductCode,
    string? BatchRequestId,
    long SupplierId,
    long CreateDateTime,
    long LastUpdateDate,
    string? Gender,
    string? Brand,
    string? Barcode,
    string? Title,
    string? CategoryName,
    string? ProductMainId,
    string? Description,
    string? StockUnitType,
    int Quantity,
    double ListPrice,
    double SalePrice,
    int VatRate,
    double DimensionalWeight,
    string? StockCode,
    string? LocationBasedDelivery,
    string? LotNumber,
    double SpecialConsumptionTax,
    TrendyolDeliveryOptionDto? DeliveryOption,
    List<TrendyolProductImageDto>? Images,
    List<TrendyolProductAttributeDto>? Attributes,
    string? PlatformListingId,
    string? StockId,
    bool HasActiveCampaign,
    bool Locked,
    long ProductContentId,
    long PimCategoryId,
    long BrandId,
    long Version,
    string? Color,
    string? Size,
    bool LockedByUnSuppliedReason,
    bool Onsale,
    string? ProductUrl);

/// <summary>
/// Trendyol ürün teslimat seçeneği.
/// </summary>
public record TrendyolDeliveryOptionDto(
    int DeliveryDuration,
    string? FastDeliveryType);

/// <summary>
/// Trendyol ürün görseli.
/// </summary>
public record TrendyolProductImageDto(
    string? Url);

/// <summary>
/// Trendyol ürün özelliği.
/// </summary>
public record TrendyolProductAttributeDto(
    long AttributeId,
    string? AttributeName,
    long? AttributeValueId,
    string? AttributeValue);

// ══════════════════════════════════════
//  TRENDYOL PRODUCT SYNC DTOs
// ══════════════════════════════════════

/// <summary>
/// Trendyol ürünlerini DB'ye senkronize etme isteği.
/// Tüm sayfalardaki ürünler otomatik çekilir ve DB'deki Product tablosuna yazılır.
/// Unique key: CompanyId + Barcode
/// </summary>
public record TrendyolSyncProductsRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    bool? Approved = null,
    bool? OnSale = null,
    bool? Archived = null);

/// <summary>
/// Trendyol ürün senkronizasyon sonucu.
/// </summary>
public record TrendyolSyncProductsResponse(
    int TotalFetched,
    int NewProducts,
    int UpdatedProducts,
    int StockChangedProducts,
    int SkippedNoBarcodeProducts,
    List<string> Errors);

// ══════════════════════════════════════
//  TRENDYOL PRODUCT HEALTH DTOs
// ══════════════════════════════════════

/// <summary>
/// Trendyol ürün senkronizasyon sağlık durumu isteği.
/// </summary>
public record TrendyolProductSyncHealthRequest(
    Guid IntegrationUserId,
    Guid CompanyId);

/// <summary>
/// Trendyol ürün senkronizasyon sağlık durumu yanıtı.
/// Trendyol API'deki ürün sayısı ile DB'deki ürün sayısını karşılaştırır.
/// </summary>
public record TrendyolProductSyncHealthResponse(
    int TotalInTrendyol,
    int TotalInDb,
    int TotalEmbedded,
    int MissingInDb,
    int MissingEmbeddings,
    float SyncRatioPercent,
    string Message);
