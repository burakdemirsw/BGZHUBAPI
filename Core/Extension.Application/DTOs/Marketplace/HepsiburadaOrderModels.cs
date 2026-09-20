using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada paket/sipariş listesi response modeli.
/// </summary>
public sealed class HepsiburadaOrderListResponse
{
    [JsonPropertyName("totalCount")]
    public int TotalCount { get; set; }

    [JsonPropertyName("limit")]
    public int Limit { get; set; }

    [JsonPropertyName("offset")]
    public int Offset { get; set; }

    [JsonPropertyName("pageCount")]
    public int PageCount { get; set; }

    [JsonPropertyName("items")]
    public List<HepsiburadaOrderListItem> Items { get; set; } = [];
}

/// <summary>
/// Hepsiburada OMS sipariş listeleme (/orders/merchantid) response modeli; satırlar sipariş kalemi bazındadır.
/// </summary>
public sealed class HepsiburadaOrderPageResponse
{
    [JsonPropertyName("totalCount")]
    public int TotalCount { get; set; }

    [JsonPropertyName("limit")]
    public int Limit { get; set; }

    [JsonPropertyName("offset")]
    public int Offset { get; set; }

    [JsonPropertyName("pageCount")]
    public int PageCount { get; set; }

    [JsonPropertyName("items")]
    public List<HepsiburadaOrderItem> Items { get; set; } = [];
}

public sealed class HepsiburadaOrderListItem
{
    [JsonPropertyName("Id")]
    public string? Id { get; set; }

    [JsonPropertyName("Barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("PackageNumber")]
    public string? PackageNumber { get; set; }

    [JsonPropertyName("OrderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("OrderNumbers")]
    public List<string> OrderNumbers { get; set; } = [];

    [JsonPropertyName("MerchantId")]
    public string? MerchantId { get; set; }

    [JsonPropertyName("ShippedDate")]
    public DateTime? ShippedDate { get; set; }

    [JsonPropertyName("DeliveredDate")]
    public DateTime? DeliveredDate { get; set; }
}

/// <summary>
/// Hepsiburada sipariş detay modeli.
/// </summary>
public sealed class HepsiburadaOrder
{
    [JsonPropertyName("orderId")]
    public string? OrderId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("paymentStatus")]
    public string? PaymentStatus { get; set; }

    [JsonPropertyName("orderDate")]
    public DateTime? OrderDate { get; set; }

    [JsonPropertyName("createdDate")]
    public DateTime? CreatedDate { get; set; }

    [JsonPropertyName("customer")]
    public HepsiburadaCustomer? Customer { get; set; }

    [JsonPropertyName("invoice")]
    public HepsiburadaInvoice? Invoice { get; set; }

    [JsonPropertyName("deliveryAddress")]
    public HepsiburadaAddress? DeliveryAddress { get; set; }

    [JsonPropertyName("items")]
    public List<HepsiburadaOrderItem> Items { get; set; } = [];
}

public sealed class HepsiburadaCustomer
{
    [JsonPropertyName("customerId")]
    public string? CustomerId { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public sealed class HepsiburadaInvoice
{
    [JsonPropertyName("turkishIdentityNumber")]
    public string? TurkishIdentityNumber { get; set; }

    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }

    [JsonPropertyName("taxOffice")]
    public string? TaxOffice { get; set; }

    [JsonPropertyName("address")]
    public HepsiburadaAddress? Address { get; set; }
}

public sealed class HepsiburadaAddress
{
    [JsonPropertyName("addressId")]
    public string? AddressId { get; set; }

    [JsonPropertyName("address")]
    public string? Address { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("countryCode")]
    public string? CountryCode { get; set; }

    [JsonPropertyName("phoneNumber")]
    public string? PhoneNumber { get; set; }

    [JsonPropertyName("alternatePhoneNumber")]
    public string? AlternatePhoneNumber { get; set; }

    [JsonPropertyName("district")]
    public string? District { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("town")]
    public string? Town { get; set; }

    [JsonPropertyName("directions")]
    public string? Directions { get; set; }

    [JsonPropertyName("postalCode")]
    public string? PostalCode { get; set; }
}

public sealed class HepsiburadaOrderItem
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("sku")]
    public string? Sku { get; set; }

    [JsonPropertyName("merchantSKU")]
    public string? MerchantSku { get; set; }

    [JsonPropertyName("productBarcode")]
    public string? ProductBarcode { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("packageNumber")]
    public string? PackageNumber { get; set; }

    [JsonPropertyName("orderId")]
    public string? OrderId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("orderDate")]
    public DateTime? OrderDate { get; set; }

    [JsonPropertyName("dueDate")]
    public DateTime? DueDate { get; set; }

    [JsonPropertyName("lastStatusUpdateDate")]
    public DateTime? LastStatusUpdateDate { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("merchantId")]
    public string? MerchantId { get; set; }

    [JsonPropertyName("customerId")]
    public string? CustomerId { get; set; }

    [JsonPropertyName("customerName")]
    public string? CustomerName { get; set; }

    [JsonPropertyName("totalPrice")]
    public HepsiburadaMoney? TotalPrice { get; set; }

    [JsonPropertyName("unitPrice")]
    public HepsiburadaMoney? UnitPrice { get; set; }

    [JsonPropertyName("purchasePrice")]
    public HepsiburadaMoney? PurchasePrice { get; set; }

    [JsonPropertyName("hbDiscount")]
    public HepsiburadaMoney? HbDiscount { get; set; }

    [JsonPropertyName("merchantDiscount")]
    public HepsiburadaMoney? MerchantDiscount { get; set; }

    [JsonPropertyName("commission")]
    public HepsiburadaMoney? Commission { get; set; }

    [JsonPropertyName("commissionRate")]
    public decimal? CommissionRate { get; set; }

    [JsonPropertyName("vat")]
    public decimal? Vat { get; set; }

    [JsonPropertyName("vatRate")]
    public decimal? VatRate { get; set; }

    [JsonPropertyName("cargoCompany")]
    public string? CargoCompany { get; set; }

    [JsonPropertyName("cargoCompanyModel")]
    public HepsiburadaCargoCompany? CargoCompanyModel { get; set; }

    [JsonPropertyName("deliveryType")]
    public string? DeliveryType { get; set; }

    [JsonPropertyName("shippingAddress")]
    public HepsiburadaAddress? ShippingAddress { get; set; }

    [JsonPropertyName("invoice")]
    public HepsiburadaInvoice? Invoice { get; set; }

    [JsonPropertyName("warehouse")]
    public HepsiburadaWarehouse? Warehouse { get; set; }

    [JsonPropertyName("properties")]
    public List<HepsiburadaProperty> Properties { get; set; } = [];

    [JsonPropertyName("discountInfo")]
    public List<JsonElement> DiscountInfo { get; set; } = [];

    [JsonPropertyName("isCancellable")]
    public bool? IsCancellable { get; set; }

    [JsonPropertyName("canCreatePackage")]
    public bool? CanCreatePackage { get; set; }

    [JsonPropertyName("isCargoChangable")]
    public bool? IsCargoChangable { get; set; }

    [JsonPropertyName("isMicroExport")]
    public bool? IsMicroExport { get; set; }
}

public sealed class HepsiburadaMoney
{
    [JsonPropertyName("currency")]
    public string? Currency { get; set; }

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }
}

public sealed class HepsiburadaCargoCompany
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("shortName")]
    public string? ShortName { get; set; }

    [JsonPropertyName("logoUrl")]
    public string? LogoUrl { get; set; }

    [JsonPropertyName("trackingUrl")]
    public string? TrackingUrl { get; set; }
}

public sealed class HepsiburadaWarehouse
{
    [JsonPropertyName("shippingModel")]
    public string? ShippingModel { get; set; }

    [JsonPropertyName("shippingAddressLabel")]
    public string? ShippingAddressLabel { get; set; }
}

public sealed class HepsiburadaProperty
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("value")]
    public string? Value { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }
}
