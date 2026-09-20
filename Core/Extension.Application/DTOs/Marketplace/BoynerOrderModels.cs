using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Boyner sipariş listesi response modeli.
/// </summary>
public sealed class BoynerOrderResponse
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
    public List<BoynerOrder> Content { get; set; } = [];
}

public sealed class BoynerOrder
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("orderId")]
    public long? OrderId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("packageNumber")]
    public string? PackageNumber { get; set; }

    [JsonPropertyName("orderDate")]
    public long? OrderDate { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("shipmentPackageStatus")]
    public string? ShipmentPackageStatus { get; set; }

    [JsonPropertyName("grossAmount")]
    public decimal? GrossAmount { get; set; }

    [JsonPropertyName("totalDiscount")]
    public decimal? TotalDiscount { get; set; }

    [JsonPropertyName("totalPrice")]
    public decimal? TotalPrice { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("customerId")]
    public long? CustomerId { get; set; }

    [JsonPropertyName("customerFullName")]
    public string? CustomerFullName { get; set; }

    [JsonPropertyName("customerEmail")]
    public string? CustomerEmail { get; set; }

    [JsonPropertyName("tcIdentityNumber")]
    public string? TcIdentityNumber { get; set; }

    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }

    [JsonPropertyName("cargoTrackingNumber")]
    public string? CargoTrackingNumber { get; set; }

    [JsonPropertyName("cargoTrackingLink")]
    public string? CargoTrackingLink { get; set; }

    [JsonPropertyName("cargoSenderNumber")]
    public string? CargoSenderNumber { get; set; }

    [JsonPropertyName("cargoProviderName")]
    public string? CargoProviderName { get; set; }

    [JsonPropertyName("isSellerCarrier")]
    public bool? IsSellerCarrier { get; set; }

    [JsonPropertyName("deliveryType")]
    public string? DeliveryType { get; set; }

    [JsonPropertyName("deliveryAddressType")]
    public string? DeliveryAddressType { get; set; }

    [JsonPropertyName("agreedDeliveryDate")]
    public long? AgreedDeliveryDate { get; set; }

    [JsonPropertyName("originShipmentDate")]
    public long? OriginShipmentDate { get; set; }

    [JsonPropertyName("lastModifiedDate")]
    public long? LastModifiedDate { get; set; }

    [JsonPropertyName("invoiceLink")]
    public string? InvoiceLink { get; set; }

    [JsonPropertyName("fastDelivery")]
    public bool? FastDelivery { get; set; }

    [JsonPropertyName("fastDeliveryType")]
    public string? FastDeliveryType { get; set; }

    [JsonPropertyName("commercial")]
    public bool? Commercial { get; set; }

    [JsonPropertyName("shipmentAddress")]
    public BoynerAddress? ShipmentAddress { get; set; }

    [JsonPropertyName("invoiceAddress")]
    public BoynerAddress? InvoiceAddress { get; set; }

    [JsonPropertyName("lines")]
    public List<BoynerOrderLine> Lines { get; set; } = [];

    [JsonPropertyName("packageHistories")]
    public List<BoynerPackageHistory> PackageHistories { get; set; } = [];
}

public sealed class BoynerOrderLine
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("productCode")]
    public string? ProductCode { get; set; }

    [JsonPropertyName("productSize")]
    public string? ProductSize { get; set; }

    [JsonPropertyName("productColor")]
    public string? ProductColor { get; set; }

    [JsonPropertyName("merchantSku")]
    public string? MerchantSku { get; set; }

    [JsonPropertyName("merchantId")]
    public long? MerchantId { get; set; }

    [JsonPropertyName("sku")]
    public string? Sku { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("salesCampaignId")]
    public long? SalesCampaignId { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("discount")]
    public decimal? Discount { get; set; }

    [JsonPropertyName("vatBaseAmount")]
    public decimal? VatBaseAmount { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("orderLineItemStatusName")]
    public string? OrderLineItemStatusName { get; set; }

    [JsonPropertyName("estimatedDeliveryEndDate")]
    public DateTime? EstimatedDeliveryEndDate { get; set; }

    [JsonPropertyName("cargoProviderName")]
    public string? CargoProviderName { get; set; }

    [JsonPropertyName("discountDetails")]
    public List<JsonElement> DiscountDetails { get; set; } = [];
}

public sealed class BoynerPackageHistory
{
    [JsonPropertyName("createdDate")]
    public long? CreatedDate { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

public sealed class BoynerAddress
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; set; }

    [JsonPropertyName("company")]
    public string? Company { get; set; }

    [JsonPropertyName("address1")]
    public string? Address1 { get; set; }

    [JsonPropertyName("address2")]
    public string? Address2 { get; set; }

    [JsonPropertyName("fullAddress")]
    public string? FullAddress { get; set; }

    [JsonPropertyName("postalCode")]
    public string? PostalCode { get; set; }

    [JsonPropertyName("countryCode")]
    public string? CountryCode { get; set; }

    [JsonPropertyName("countryName")]
    public string? CountryName { get; set; }

    [JsonPropertyName("cityCode")]
    public string? CityCode { get; set; }

    [JsonPropertyName("cityName")]
    public string? CityName { get; set; }

    [JsonPropertyName("districtCode")]
    public string? DistrictCode { get; set; }

    [JsonPropertyName("districtName")]
    public string? DistrictName { get; set; }

    [JsonPropertyName("neighborhoodCode")]
    public string? NeighborhoodCode { get; set; }

    [JsonPropertyName("neighborhoodName")]
    public string? NeighborhoodName { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("taxOffice")]
    public string? TaxOffice { get; set; }

    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }
}
