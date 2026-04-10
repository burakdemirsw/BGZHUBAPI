using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Application.DTOs.Trendyol;

// ══════════════════════════════════════
//  TRENDYOL ORDER DTOs
// ══════════════════════════════════════

/// <summary>
/// Trendyol sipariş paketi statüleri.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TrendyolOrderStatus
{
    Created,
    Picking,
    Invoiced,
    Shipped,
    Cancelled,
    Delivered,
    UnDelivered,
    Returned
}

/// <summary>
/// Trendyol sipariş sıralama alanları.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TrendyolShipmentOrderByField
{
    PackageLastModifiedDate,
    CreatedDate
}

/// <summary>
/// Trendyol sipariş paketlerini filtreli olarak çekme isteği.
/// GET /integration/order/sellers/{sellerId}/orders
/// </summary>
public record TrendyolShipmentPackagesFilterRequest(
    Guid IntegrationUserId,
    Guid CompanyId,
    long? StartDate = null,
    long? EndDate = null,
    int Page = 0,
    int Size = 200,
    string? OrderNumber = null,
    TrendyolOrderStatus? Status = null,
    TrendyolShipmentOrderByField? OrderByField = null,
    TrendyolOrderByDirection? OrderByDirection = null,
    List<long>? ShipmentPackageIds = null);

/// <summary>
/// Trendyol sipariş paketleri sayfalı API yanıtı.
/// </summary>
public record TrendyolShipmentPackagesPagedResponse(
    int Page,
    int Size,
    int TotalPages,
    long TotalElements,
    List<TrendyolShipmentPackageDto> Content);

/// <summary>
/// Trendyol sipariş paketi bilgisi.
/// </summary>
public record TrendyolShipmentPackageDto(
    long Id,
    string? ShipmentNumber,
    string? OrderNumber,
    double GrossAmount,
    double TotalDiscount,
    double TotalTyDiscount,
    string? TaxNumber,
    TrendyolAddressDto? InvoiceAddress,
    string? CustomerFirstName,
    string? CustomerLastName,
    string? CustomerEmail,
    long CustomerId,
    string? CustomerTckn,
    TrendyolAddressDto? ShipmentAddress,
    string? ShipmentPackageStatus,
    string? Status,
    string? DeliveryType,
    long? TimeSlotId,
    long? EstimatedDeliveryStartDate,
    long? EstimatedDeliveryEndDate,
    double TotalPrice,
    long? AgreedDeliveryDate,
    bool AgreedDeliveryDateExtendible,
    long? AgreedDeliveryExtensionStartDate,
    long? AgreedDeliveryExtensionEndDate,
    long? ExtendedAgreedDeliveryDate,
    double Deci,
    string? CargoTrackingNumber,
    string? CargoTrackingLink,
    string? CargoSenderNumber,
    string? CargoProviderName,
    long? CargoProviderId,
    List<TrendyolOrderLineDto>? Lines,
    List<TrendyolPackageHistoryDto>? PackageHistory,
    int? WarehouseId);

/// <summary>
/// Trendyol adres bilgisi (fatura ve gönderi adresi için ortak).
/// </summary>
public record TrendyolAddressDto(
    long Id,
    string? FirstName,
    string? LastName,
    string? Address1,
    string? Address2,
    string? City,
    int CityCode,
    string? District,
    int DistrictId,
    string? PostalCode,
    string? CountryCode,
    long NeighborhoodId,
    string? Neighborhood,
    string? FullName,
    string? FullAddress);

/// <summary>
/// Trendyol sipariş satır kalemi.
/// </summary>
public record TrendyolOrderLineDto(
    long Id,
    string? ProductSize,
    string? ProductColor,
    string? MerchantSku,
    string? ProductName,
    long ProductCode,
    long MerchantId,
    double Amount,
    double Discount,
    double TyDiscount,
    string? CurrencyCode,
    string? ProductCategory,
    string? ShipmentType,
    bool Gift,
    bool FastDelivery,
    string? FastDeliveryType,
    string? Sku,
    double VatBaseAmount,
    string? Barcode,
    string? OrderLineItemStatusName,
    double Price,
    int Quantity,
    List<string>? FastDeliveryOptions,
    long? SalesCampaignId,
    string? ProductSellerCode,
    string? DeliveryFeeType,
    double LaborCostPerItem);

/// <summary>
/// Trendyol paket durum geçmişi.
/// </summary>
public record TrendyolPackageHistoryDto(
    long CreatedDate,
    string? Status);
