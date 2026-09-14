using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Trendyol sipariş (shipment package) listesi response modeli.
/// </summary>
public sealed class TrendyolOrderResponse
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
    public List<TrendyolOrder> Content { get; set; } = [];
}

public sealed class TrendyolOrder
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("orderDate")]
    public long? OrderDate { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("shipmentPackageStatus")]
    public string? ShipmentPackageStatus { get; set; }

    [JsonPropertyName("grossAmount")]
    public decimal? GrossAmount { get; set; }

    [JsonPropertyName("totalPrice")]
    public decimal? TotalPrice { get; set; }

    [JsonPropertyName("totalDiscount")]
    public decimal? TotalDiscount { get; set; }

    [JsonPropertyName("totalTyDiscount")]
    public decimal? TotalTyDiscount { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("customerId")]
    public long? CustomerId { get; set; }

    [JsonPropertyName("customerFirstName")]
    public string? CustomerFirstName { get; set; }

    [JsonPropertyName("customerLastName")]
    public string? CustomerLastName { get; set; }

    [JsonPropertyName("customerEmail")]
    public string? CustomerEmail { get; set; }

    [JsonPropertyName("tcIdentityNumber")]
    public string? TcIdentityNumber { get; set; }

    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }

    [JsonPropertyName("cargoTrackingNumber")]
    public long? CargoTrackingNumber { get; set; }

    [JsonPropertyName("cargoTrackingLink")]
    public string? CargoTrackingLink { get; set; }

    [JsonPropertyName("cargoSenderNumber")]
    public string? CargoSenderNumber { get; set; }

    [JsonPropertyName("cargoProviderName")]
    public string? CargoProviderName { get; set; }

    [JsonPropertyName("deliveryType")]
    public string? DeliveryType { get; set; }

    [JsonPropertyName("deliveryAddressType")]
    public string? DeliveryAddressType { get; set; }

    [JsonPropertyName("estimatedDeliveryStartDate")]
    public long? EstimatedDeliveryStartDate { get; set; }

    [JsonPropertyName("estimatedDeliveryEndDate")]
    public long? EstimatedDeliveryEndDate { get; set; }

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

    [JsonPropertyName("micro")]
    public bool? Micro { get; set; }

    [JsonPropertyName("giftBoxRequested")]
    public bool? GiftBoxRequested { get; set; }

    [JsonPropertyName("containsDangerousProduct")]
    public bool? ContainsDangerousProduct { get; set; }

    [JsonPropertyName("shipmentAddress")]
    public TrendyolAddress? ShipmentAddress { get; set; }

    [JsonPropertyName("invoiceAddress")]
    public TrendyolAddress? InvoiceAddress { get; set; }

    [JsonPropertyName("lines")]
    public List<TrendyolOrderLine> Lines { get; set; } = [];

    [JsonPropertyName("packageHistories")]
    public List<TrendyolPackageHistory> PackageHistories { get; set; } = [];
}

public sealed class TrendyolOrderLine
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("productCode")]
    public long? ProductCode { get; set; }

    [JsonPropertyName("productSize")]
    public string? ProductSize { get; set; }

    [JsonPropertyName("productColor")]
    public string? ProductColor { get; set; }

    [JsonPropertyName("productOrigin")]
    public string? ProductOrigin { get; set; }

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

    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("discount")]
    public decimal? Discount { get; set; }

    [JsonPropertyName("tyDiscount")]
    public decimal? TyDiscount { get; set; }

    [JsonPropertyName("vatBaseAmount")]
    public decimal? VatBaseAmount { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("orderLineItemStatusName")]
    public string? OrderLineItemStatusName { get; set; }

    [JsonPropertyName("discountDetails")]
    public List<TrendyolDiscountDetail> DiscountDetails { get; set; } = [];

    [JsonPropertyName("fastDeliveryOptions")]
    public List<TrendyolFastDeliveryOption> FastDeliveryOptions { get; set; } = [];
}

public sealed class TrendyolDiscountDetail
{
    [JsonPropertyName("lineItemPrice")]
    public decimal? LineItemPrice { get; set; }

    [JsonPropertyName("lineItemDiscount")]
    public decimal? LineItemDiscount { get; set; }

    [JsonPropertyName("lineItemTyDiscount")]
    public decimal? LineItemTyDiscount { get; set; }
}

public sealed class TrendyolFastDeliveryOption
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

public sealed class TrendyolPackageHistory
{
    [JsonPropertyName("createdDate")]
    public long CreatedDate { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

public sealed class TrendyolAddress
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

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

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("cityCode")]
    public int? CityCode { get; set; }

    [JsonPropertyName("district")]
    public string? District { get; set; }

    [JsonPropertyName("districtId")]
    public int? DistrictId { get; set; }

    [JsonPropertyName("neighborhood")]
    public string? Neighborhood { get; set; }

    [JsonPropertyName("neighborhoodId")]
    public int? NeighborhoodId { get; set; }

    [JsonPropertyName("postalCode")]
    public string? PostalCode { get; set; }

    [JsonPropertyName("countryCode")]
    public string? CountryCode { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("taxOffice")]
    public string? TaxOffice { get; set; }

    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }
}
