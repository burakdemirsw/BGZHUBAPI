using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Beymen sipariş (shipment) listesi response modeli.
/// </summary>
public sealed class BeymenOrderResponse
{
    [JsonPropertyName("items")]
    public List<BeymenOrder> Items { get; set; } = [];

    [JsonPropertyName("page")]
    public string? Page { get; set; }

    [JsonPropertyName("itemsPerPage")]
    public string? ItemsPerPage { get; set; }

    [JsonPropertyName("pageCount")]
    public string? PageCount { get; set; }

    [JsonPropertyName("total")]
    public string? Total { get; set; }
}

public sealed class BeymenOrder
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("merchantId")]
    public string? MerchantId { get; set; }

    [JsonPropertyName("externalMerchantId")]
    public string? ExternalMerchantId { get; set; }

    [JsonPropertyName("orderId")]
    public string? OrderId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("mpOrderId")]
    public string? MpOrderId { get; set; }

    [JsonPropertyName("orderDate")]
    public DateTime? OrderDate { get; set; }

    [JsonPropertyName("customerDeliveryDate")]
    public DateTime? CustomerDeliveryDate { get; set; }

    [JsonPropertyName("canceledDateTime")]
    public DateTime? CanceledDateTime { get; set; }

    [JsonPropertyName("maxPermittedShippingTime")]
    public DateTime? MaxPermittedShippingTime { get; set; }

    [JsonPropertyName("shipmentNumber")]
    public string? ShipmentNumber { get; set; }

    [JsonPropertyName("shipmentProvider")]
    public string? ShipmentProvider { get; set; }

    [JsonPropertyName("shipmentTrackingNumber")]
    public string? ShipmentTrackingNumber { get; set; }

    [JsonPropertyName("shipmentTrackingUrl")]
    public string? ShipmentTrackingUrl { get; set; }

    [JsonPropertyName("shipmentStatus")]
    public int? ShipmentStatus { get; set; }

    [JsonPropertyName("customerName")]
    public string? CustomerName { get; set; }

    [JsonPropertyName("customerPhoneNumber")]
    public string? CustomerPhoneNumber { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal? TotalAmount { get; set; }

    [JsonPropertyName("totalVatAmount")]
    public decimal? TotalVatAmount { get; set; }

    [JsonPropertyName("totalCouponAmount")]
    public decimal? TotalCouponAmount { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("merchantName")]
    public string? MerchantName { get; set; }

    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }

    [JsonPropertyName("paymentPeriod")]
    public int? PaymentPeriod { get; set; }

    [JsonPropertyName("fraudCheck")]
    public bool? FraudCheck { get; set; }

    [JsonPropertyName("isAlternativeDelivery")]
    public bool? IsAlternativeDelivery { get; set; }

    [JsonPropertyName("isMissingOrder")]
    public bool? IsMissingOrder { get; set; }

    [JsonPropertyName("isMultipleGiftPackage")]
    public bool? IsMultipleGiftPackage { get; set; }

    [JsonPropertyName("isReturnedShipment")]
    public bool? IsReturnedShipment { get; set; }

    [JsonPropertyName("orderLineIds")]
    public List<string> OrderLineIds { get; set; } = [];

    [JsonPropertyName("shipmentLines")]
    public List<BeymenShipmentLine> ShipmentLines { get; set; } = [];

    [JsonPropertyName("shipmentAddress")]
    public BeymenAddress? ShipmentAddress { get; set; }

    [JsonPropertyName("invoiceAddress")]
    public BeymenAddress? InvoiceAddress { get; set; }

    [JsonPropertyName("sellerAddress")]
    public BeymenAddress? SellerAddress { get; set; }
}

public sealed class BeymenShipmentLine
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("productId")]
    public string? ProductId { get; set; }

    [JsonPropertyName("orderLineId")]
    public string? OrderLineId { get; set; }

    [JsonPropertyName("orderLineIds")]
    public List<string> OrderLineIds { get; set; } = [];

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("couponPrice")]
    public decimal? CouponPrice { get; set; }

    [JsonPropertyName("vatAmount")]
    public decimal? VatAmount { get; set; }

    [JsonPropertyName("vatRate")]
    public int? VatRate { get; set; }

    [JsonPropertyName("commission")]
    public decimal? Commission { get; set; }

    [JsonPropertyName("desi")]
    public decimal? Desi { get; set; }

    [JsonPropertyName("gift")]
    public bool? Gift { get; set; }

    [JsonPropertyName("giftNote")]
    public string? GiftNote { get; set; }

    [JsonPropertyName("isMissingLine")]
    public bool? IsMissingLine { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("product")]
    public BeymenProduct? Product { get; set; }
}

public sealed class BeymenProduct
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("modelCode")]
    public string? ModelCode { get; set; }

    [JsonPropertyName("stockCode")]
    public string? StockCode { get; set; }

    [JsonPropertyName("color")]
    public string? Color { get; set; }

    [JsonPropertyName("merchantColorCode")]
    public string? MerchantColorCode { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("size")]
    public BeymenNamedValue? Size { get; set; }

    [JsonPropertyName("brand")]
    public BeymenNamedValue? Brand { get; set; }

    [JsonPropertyName("category")]
    public BeymenNamedValue? Category { get; set; }

    [JsonPropertyName("gender")]
    public BeymenNamedValue? Gender { get; set; }

    [JsonPropertyName("platformColor")]
    public BeymenNamedValue? PlatformColor { get; set; }

    [JsonPropertyName("images")]
    public List<string> Images { get; set; } = [];
}

/// <summary>
/// Beymen tarafındaki id/name/code yapısındaki ortak referans modeli (size, brand, category, gender, color).
/// </summary>
public sealed class BeymenNamedValue
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }
}

public sealed class BeymenAddress
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("externalId")]
    public string? ExternalId { get; set; }

    [JsonPropertyName("customerName")]
    public string? CustomerName { get; set; }

    [JsonPropertyName("company")]
    public string? Company { get; set; }

    [JsonPropertyName("address")]
    public string? Address { get; set; }

    [JsonPropertyName("cityCode")]
    public string? CityCode { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("districtCode")]
    public string? DistrictCode { get; set; }

    [JsonPropertyName("district")]
    public string? District { get; set; }

    [JsonPropertyName("neighborhood")]
    public string? Neighborhood { get; set; }

    [JsonPropertyName("neighborhoodCode")]
    public string? NeighborhoodCode { get; set; }

    [JsonPropertyName("postcode")]
    public string? Postcode { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("tcIdentityNumber")]
    public string? TcIdentityNumber { get; set; }

    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }

    [JsonPropertyName("taxHouse")]
    public string? TaxHouse { get; set; }
}
