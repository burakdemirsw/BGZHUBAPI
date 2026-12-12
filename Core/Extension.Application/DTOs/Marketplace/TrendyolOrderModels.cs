using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol sipariş paketleri listesi response modeli (getShipmentPackages, GET /orders).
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

    /// <summary>Trendyol'dan gelmez: sipariş tarihine göre listede okuma sınırına varıldı, liste eksiktir.</summary>
    [JsonPropertyName("isTruncated"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsTruncated { get; set; }
}

/// <summary>
/// Trendyol sipariş paketlerini akış ile çekme response modeli (getShipmentPackagesStream, GET /orders/stream).
/// Sayfa bilgisi yerine imleç döner: hasMore true olduğu sürece nextCursor değiştirilmeden bir sonraki istekte gönderilir.
/// </summary>
public sealed class TrendyolOrderStreamResponse
{
    [JsonPropertyName("hasMore")]
    public bool? HasMore { get; set; }

    [JsonPropertyName("nextCursor")]
    public string? NextCursor { get; set; }

    [JsonPropertyName("size")]
    public int? Size { get; set; }

    [JsonPropertyName("content")]
    public List<TrendyolOrder> Content { get; set; } = [];
}

/// <summary>
/// Trendyol sipariş paketi (shipment package).
/// </summary>
public sealed class TrendyolOrder
{
    /// <summary>Paket id'si.</summary>
    [JsonPropertyName("shipmentPackageId")]
    public long? ShipmentPackageId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("orderDate")]
    public long? OrderDate { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("shipmentPackageStatus")]
    public string? ShipmentPackageStatus { get; set; }

    /// <summary>"Alışveriş Kredisi", "Banka Kartı", "Kredi Kartı", "Cüzdan - Trendpay", "Şimdi Al Sonra Öde - Trendpay" veya "-".</summary>
    [JsonPropertyName("paymentMethod")]
    public string? PaymentMethod { get; set; }

    /// <summary>Müşterinin bulunduğu, sipariş verdiği ülke.</summary>
    [JsonPropertyName("orderCountryCode")]
    public string? OrderCountryCode { get; set; }

    /// <summary>Paketin toplam brüt tutarı (indirimsiz).</summary>
    [JsonPropertyName("packageGrossAmount")]
    public decimal? PackageGrossAmount { get; set; }

    /// <summary>Satıcı indirim tutarı.</summary>
    [JsonPropertyName("packageSellerDiscount")]
    public decimal? PackageSellerDiscount { get; set; }

    /// <summary>Trendyol indirimi; commercial true ise dolu gelebilir, false ise 0.</summary>
    [JsonPropertyName("packageTyDiscount")]
    public decimal? PackageTyDiscount { get; set; }

    /// <summary>Toplam indirim (packageSellerDiscount + packageTyDiscount).</summary>
    [JsonPropertyName("packageTotalDiscount")]
    public decimal? PackageTotalDiscount { get; set; }

    /// <summary>Paketin toplam net fiyatı (indirimli).</summary>
    [JsonPropertyName("packageTotalPrice")]
    public decimal? PackageTotalPrice { get; set; }

    [JsonPropertyName("discountDisplays")]
    public List<TrendyolDiscountDisplay> DiscountDisplays { get; set; } = [];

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

    [JsonPropertyName("identityNumber")]
    public string? IdentityNumber { get; set; }

    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }

    [JsonPropertyName("supplierId")]
    public long? SupplierId { get; set; }

    /// <summary>1: TR core, 25: luxury kanalından gelen sipariş.</summary>
    [JsonPropertyName("channelId")]
    public int? ChannelId { get; set; }

    // Değer long sınırını aşabilir ve bazı kayıtlarda metin olarak gelir.
    [JsonPropertyName("cargoTrackingNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoTrackingNumber { get; set; }

    [JsonPropertyName("cargoTrackingLink")]
    public string? CargoTrackingLink { get; set; }

    [JsonPropertyName("cargoSenderNumber")]
    public string? CargoSenderNumber { get; set; }

    [JsonPropertyName("cargoProviderName")]
    public string? CargoProviderName { get; set; }

    [JsonPropertyName("cargoDeci")]
    public decimal? CargoDeci { get; set; }

    /// <summary>Türkiye Marketplace için her zaman null döner.</summary>
    [JsonPropertyName("sellerDeliveryMethod")]
    public string? SellerDeliveryMethod { get; set; }

    /// <summary>Türkiye Marketplace için her zaman null döner.</summary>
    [JsonPropertyName("sellerOtpCode")]
    public string? SellerOtpCode { get; set; }

    /// <summary>Satıcı anlaşmasında 1; Trendyol anlaşmasında alan gelmez.</summary>
    [JsonPropertyName("whoPays")]
    public int? WhoPays { get; set; }

    [JsonPropertyName("deliveryType")]
    public string? DeliveryType { get; set; }

    [JsonPropertyName("deliveryAddressType")]
    public string? DeliveryAddressType { get; set; }

    [JsonPropertyName("timeSlotId")]
    public long? TimeSlotId { get; set; }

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

    [JsonPropertyName("fastDelivery")]
    public bool? IsFastDelivery { get; set; }

    [JsonPropertyName("fastDeliveryType")]
    public string? FastDeliveryType { get; set; }

    [JsonPropertyName("deliveredByService")]
    public bool? IsDeliveredByService { get; set; }

    [JsonPropertyName("warehouseId")]
    public long? WarehouseId { get; set; }

    /// <summary>Kurumsal fatura istenmişse true; bu durumda fatura adresinde taxOffice/taxNumber döner.</summary>
    [JsonPropertyName("commercial")]
    public bool? IsCommercial { get; set; }

    [JsonPropertyName("invoiceLink")]
    public string? InvoiceLink { get; set; }

    [JsonPropertyName("invoiceNumber")]
    public string? InvoiceNumber { get; set; }

    [JsonPropertyName("invoiceStatus")]
    public string? InvoiceStatus { get; set; }

    // Yalnızca Trendyol Yurt Dışı Aracılığı siparişlerinde invoiceStatus=Rejected iken döner; şeması belgelenmediği için ham tutulur.
    [JsonPropertyName("invoiceRejectedReasonKeys")]
    public JsonElement? InvoiceRejectedReasonKeys { get; set; }

    /// <summary>Mikro ihracat siparişlerinde true.</summary>
    [JsonPropertyName("micro")]
    public bool? IsMicroExport { get; set; }

    /// <summary>Mikro ihracatta dolu gelir.</summary>
    [JsonPropertyName("etgbNo")]
    public string? EtgbNo { get; set; }

    /// <summary>Mikro ihracatta dolu gelir.</summary>
    [JsonPropertyName("etgbDate")]
    public long? EtgbDate { get; set; }

    /// <summary>Mikro siparişlerde string olarak döner.</summary>
    [JsonPropertyName("hsCode")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? HsCode { get; set; }

    /// <summary>Mikro ihracatta pakette pil, parfüm gibi tehlikeli ürün varsa true.</summary>
    [JsonPropertyName("containsDangerousProduct")]
    public bool? HasDangerousProduct { get; set; }

    [JsonPropertyName("giftBoxRequested")]
    public bool? IsGiftBoxRequested { get; set; }

    [JsonPropertyName("3pByTrendyol")]
    public bool? Is3pByTrendyol { get; set; }

    [JsonPropertyName("isCod")]
    public bool? IsCashOnDelivery { get; set; }

    /// <summary>Trendyol Yurt Dışı Aracılığı siparişlerinde true.</summary>
    [JsonPropertyName("is4P")]
    public bool? Is4P { get; set; }

    /// <summary>Paketin nasıl oluştuğu: order-creation, split, cancel veya transfer.</summary>
    [JsonPropertyName("createdBy")]
    public string? CreatedBy { get; set; }

    /// <summary>İptal/bölme işlemlerinden sonra dolar; ilk paketin id'lerini verir.</summary>
    [JsonPropertyName("originPackageIds")]
    public List<long>? OriginPackageIds { get; set; }

    [JsonPropertyName("shipmentNumber")]
    public long? ShipmentNumber { get; set; }

    [JsonPropertyName("shipmentAddress")]
    public TrendyolAddress? ShipmentAddress { get; set; }

    /// <summary>Trendyol Yurt Dışı Aracılığı siparişlerinde "DSM Grup Danışmanlık" bilgileri döner.</summary>
    [JsonPropertyName("invoiceAddress")]
    public TrendyolAddress? InvoiceAddress { get; set; }

    [JsonPropertyName("lines")]
    public List<TrendyolOrderLine> Lines { get; set; } = [];

    [JsonPropertyName("packageHistories")]
    public List<TrendyolPackageHistory> PackageHistories { get; set; } = [];
}

public sealed class TrendyolDiscountDisplay
{
    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("discountAmount")]
    public decimal? DiscountAmount { get; set; }
}

public sealed class TrendyolOrderLine
{
    /// <summary>Sipariş satır id'si; paket statü bildiriminde (updatePackage) lineId olarak gönderilir.</summary>
    [JsonPropertyName("lineId")]
    public long? LineId { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("contentId")]
    public long? ContentId { get; set; }

    [JsonPropertyName("productSize")]
    public string? ProductSize { get; set; }

    [JsonPropertyName("productColor")]
    public string? ProductColor { get; set; }

    [JsonPropertyName("productOrigin")]
    public string? ProductOrigin { get; set; }

    [JsonPropertyName("productCategoryId")]
    public long? ProductCategoryId { get; set; }

    [JsonPropertyName("businessUnit")]
    public string? BusinessUnit { get; set; }

    /// <summary>Satıcı stok kodu.</summary>
    [JsonPropertyName("stockCode")]
    public string? StockCode { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("sellerId")]
    public long? SellerId { get; set; }

    [JsonPropertyName("salesCampaignId")]
    public long? SalesCampaignId { get; set; }

    /// <summary>Birim brüt fiyat (indirimsiz).</summary>
    [JsonPropertyName("lineGrossAmount")]
    public decimal? LineGrossAmount { get; set; }

    /// <summary>Birim toplam indirim (lineSellerDiscount + lineTyDiscount).</summary>
    [JsonPropertyName("lineTotalDiscount")]
    public decimal? LineTotalDiscount { get; set; }

    /// <summary>Birim satıcı indirimi (item'ların ortalaması).</summary>
    [JsonPropertyName("lineSellerDiscount")]
    public decimal? LineSellerDiscount { get; set; }

    /// <summary>Birim Trendyol indirimi (item'ların ortalaması).</summary>
    [JsonPropertyName("lineTyDiscount")]
    public decimal? LineTyDiscount { get; set; }

    /// <summary>Net birim fiyat (lineGrossAmount - lineSellerDiscount - lineTyDiscount).</summary>
    [JsonPropertyName("lineUnitPrice")]
    public decimal? LineUnitPrice { get; set; }

    [JsonPropertyName("vatRate")]
    public decimal? VatRate { get; set; }

    /// <summary>Komisyon oranı.</summary>
    [JsonPropertyName("commission")]
    public decimal? Commission { get; set; }

    [JsonPropertyName("currencyCode")]
    public string? CurrencyCode { get; set; }

    [JsonPropertyName("orderLineItemStatusName")]
    public string? OrderLineItemStatusName { get; set; }

    [JsonPropertyName("cancelledBy")]
    public string? CancelledBy { get; set; }

    [JsonPropertyName("cancelReason")]
    public string? CancelReason { get; set; }

    [JsonPropertyName("cancelReasonCode")]
    public int? CancelReasonCode { get; set; }

    [JsonPropertyName("defectiveClaimListingInsight")]
    public string? DefectiveClaimListingInsight { get; set; }

    /// <summary>Her bir adet (item) için ayrı indirim detayı.</summary>
    [JsonPropertyName("discountDetails")]
    public List<TrendyolDiscountDetail> DiscountDetails { get; set; } = [];

    [JsonPropertyName("fastDeliveryOptions")]
    public List<TrendyolFastDeliveryOption> FastDeliveryOptions { get; set; } = [];
}

public sealed class TrendyolDiscountDetail
{
    [JsonPropertyName("lineItemId")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? LineItemId { get; set; }

    /// <summary>İndirimli birim fiyat (lineGrossAmount - lineItemSellerDiscount - lineItemTyDiscount).</summary>
    [JsonPropertyName("lineItemPrice")]
    public decimal? LineItemPrice { get; set; }

    [JsonPropertyName("lineItemSellerDiscount")]
    public decimal? LineItemSellerDiscount { get; set; }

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
    public long? CreatedDate { get; set; }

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

    [JsonPropertyName("addressLines")]
    public TrendyolAddressLines? AddressLines { get; set; }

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

    /// <summary>CEE bölgesi için gelir.</summary>
    [JsonPropertyName("countyId")]
    public int? CountyId { get; set; }

    /// <summary>CEE bölgesi için gelir.</summary>
    [JsonPropertyName("countyName")]
    public string? CountyName { get; set; }

    /// <summary>GULF bölgesi için gelir.</summary>
    [JsonPropertyName("shortAddress")]
    public string? ShortAddress { get; set; }

    /// <summary>GULF bölgesi için gelir.</summary>
    [JsonPropertyName("stateName")]
    public string? StateName { get; set; }

    [JsonPropertyName("postalCode")]
    public string? PostalCode { get; set; }

    [JsonPropertyName("countryCode")]
    public string? CountryCode { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("sector")]
    public string? Sector { get; set; }

    [JsonPropertyName("latitude")]
    public string? Latitude { get; set; }

    [JsonPropertyName("longitude")]
    public string? Longitude { get; set; }

    /// <summary>Yalnızca kurumsal faturada (commercial=true) döner.</summary>
    [JsonPropertyName("taxOffice")]
    public string? TaxOffice { get; set; }

    /// <summary>Yalnızca kurumsal faturada (commercial=true) döner.</summary>
    [JsonPropertyName("taxNumber")]
    public string? TaxNumber { get; set; }
}

public sealed class TrendyolAddressLines
{
    [JsonPropertyName("addressLine1")]
    public string? AddressLine1 { get; set; }

    [JsonPropertyName("addressLine2")]
    public string? AddressLine2 { get; set; }
}

/// <summary>
/// Trendyol paket statü bildirimi istek gövdesi (updatePackage, PUT /shipment-packages/{packageId}).
/// Yalnızca Picking ve Invoiced elle bildirilebilir; önce Picking, sonra Invoiced gönderilmelidir.
/// Invoiced için params.invoiceNumber zorunludur, Picking için params boş nesnedir.
/// </summary>
public sealed record TrendyolUpdatePackageBody(
    [property: JsonPropertyName("lines")] IReadOnlyList<TrendyolUpdatePackageLine> Lines,
    [property: JsonPropertyName("params")] TrendyolUpdatePackageParams Params,
    [property: JsonPropertyName("status")] string Status);

/// <summary>
/// Statüsü bildirilen sipariş satırı; lineId long, quantity int gönderilmelidir.
/// </summary>
public sealed record TrendyolUpdatePackageLine(
    [property: JsonPropertyName("lineId")] long LineId,
    [property: JsonPropertyName("quantity")] int Quantity);

public sealed record TrendyolUpdatePackageParams(
    [property: JsonPropertyName("invoiceNumber"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InvoiceNumber = null);

/// <summary>
/// Trendyol fatura linki gönderme istek gövdesi (sendInvoiceLink). Başarıda gövdesiz HTTP 201 döner.
/// </summary>
/// <param name="InvoiceLink">Fatura PDF adresi.</param>
/// <param name="ShipmentPackageId">Faturanın ait olduğu paket id'si.</param>
/// <param name="InvoiceDateTime">Fatura tarihi (unix zaman damgası).</param>
/// <param name="InvoiceNumber">Fatura numarası.</param>
public sealed record TrendyolSendInvoiceLinkBody(
    [property: JsonPropertyName("invoiceLink")] string InvoiceLink,
    [property: JsonPropertyName("shipmentPackageId")] long ShipmentPackageId,
    [property: JsonPropertyName("invoiceDateTime"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? InvoiceDateTime = null,
    [property: JsonPropertyName("invoiceNumber"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InvoiceNumber = null);

/// <summary>
/// Trendyol fatura linki silme istek gövdesi. Başarıda gövdesiz HTTP 202 döner.
/// </summary>
/// <param name="ServiceSourceId">Faturası silinecek paketin shipmentPackageId değeri.</param>
/// <param name="CustomerId">Sipariş paketleri çekme servisinden alınan müşteri id'si.</param>
public sealed record TrendyolDeleteInvoiceLinkBody(
    [property: JsonPropertyName("serviceSourceId")] long ServiceSourceId,
    [property: JsonPropertyName("customerId")] long CustomerId)
{
    /// <summary>Trendyol sözleşmesi gereği her zaman 1 gönderilir.</summary>
    [JsonPropertyName("channelId")]
    public int ChannelId { get; init; } = 1;
}
