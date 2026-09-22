using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

// ══════════════════════════════════════════════════════════════
// Sipariş (GET /rest/delivery/v1/shipmentPackages)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// n11 sipariş paketi listesi. Her kayıt bir paket (shipment package) ve satırlarıdır.
/// </summary>
public sealed class N11OrderPage
{
    public int? PageCount { get; set; }
    public int? TotalPages { get; set; }
    public int? Page { get; set; }
    public int? Size { get; set; }
    public List<N11ShipmentPackage> Content { get; set; } = [];
}

public sealed class N11ShipmentPackage
{
    /// <summary>Paket numarası; konuma özel teslimat siparişlerinde null döner.</summary>
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Id { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? OrderNumber { get; set; }

    public string? CustomerEmail { get; set; }

    [JsonPropertyName("customerfullName")]
    public string? CustomerFullName { get; set; }

    public long? CustomerId { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? TaxId { get; set; }

    public string? TaxOffice { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? TcIdentityNumber { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoSenderNumber { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoTrackingNumber { get; set; }

    public string? CargoTrackingLink { get; set; }
    public long? ShipmentCompanyId { get; set; }
    public string? CargoProviderName { get; set; }

    /// <summary>1 kargo, 2 diğer.</summary>
    public int? ShipmentMethod { get; set; }

    [JsonPropertyName("installmentChargeWithVATprice")]
    public decimal? InstallmentChargeWithVatPrice { get; set; }

    /// <summary>Unix ms.</summary>
    public long? LastModifiedDate { get; set; }

    /// <summary>Unix ms.</summary>
    public long? AgreedDeliveryDate { get; set; }

    public decimal? TotalAmount { get; set; }
    public decimal? TotalDiscountAmount { get; set; }

    /// <summary>Created, Picking, Shipped, Cancelled, Delivered, Unpacked, UnSupplied.</summary>
    public string? ShipmentPackageStatus { get; set; }

    public long? SellerId { get; set; }

    /// <summary>e-ihracat (mikro ihracat) siparişinde true, yurt içinde null.</summary>
    [JsonPropertyName("micro")]
    public bool? IsMicroExport { get; set; }

    /// <summary>KTN, EASYPOINT, PUP veya null.</summary>
    public string? DeliveryAddressType { get; set; }

    public string? InvoiceLink { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? InvoiceDate { get; set; }

    public string? EtgbNo { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? EtgbDate { get; set; }

    public N11Address? BillingAddress { get; set; }
    public N11Address? ShippingAddress { get; set; }
    public List<N11OrderLine> Lines { get; set; } = [];
    public List<N11PackageHistory> PackageHistories { get; set; } = [];
}

public sealed class N11Address
{
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? Neighborhood { get; set; }
    public string? FullName { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Gsm { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? TcId { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? PostalCode { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? TaxId { get; set; }

    public string? TaxHouse { get; set; }

    /// <summary>1 bireysel, 2 kurumsal.</summary>
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? InvoiceType { get; set; }

    public string? CountryCode { get; set; }
}

public sealed class N11OrderLine
{
    public int? Quantity { get; set; }
    public long? ProductId { get; set; }
    public string? ProductName { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? StockCode { get; set; }

    public List<N11VariantAttribute> VariantAttributes { get; set; } = [];
    public List<JsonElement>? CustomTextOptionValues { get; set; }

    /// <summary>İndirim öncesi birim fiyat.</summary>
    public decimal? Price { get; set; }

    public decimal? DueAmount { get; set; }

    [JsonPropertyName("installmentChargeWithVAT")]
    public decimal? InstallmentChargeWithVat { get; set; }

    public decimal? SellerCouponDiscount { get; set; }
    public decimal? SellerCampaignCommissionDiscount { get; set; }
    public decimal? SellerDiscount { get; set; }
    public decimal? MallDiscount { get; set; }

    /// <summary>Faturalanacak tutar: (price × quantity) − (sellerDiscount + sellerCouponDiscount).</summary>
    public decimal? SellerInvoiceAmount { get; set; }

    public decimal? TotalMallDiscountPrice { get; set; }
    public decimal? TotalSellerDiscountPrice { get; set; }
    public long? OrderLineId { get; set; }
    public string? OrderItemLineItemStatusName { get; set; }
    public decimal? VatRate { get; set; }
    public decimal? CommissionRate { get; set; }
    public decimal? SellerCampaignCommissionRate { get; set; }
    public decimal? TaxDeductionRate { get; set; }

    [JsonPropertyName("totalLaborCostExcludingVAT")]
    public decimal? TotalLaborCostExcludingVat { get; set; }

    public decimal? NetMarketingFeeRate { get; set; }
    public decimal? NetMarketplaceFeeRate { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Barcode { get; set; }

    /// <summary>1, 3 veya 5.</summary>
    public int? DeliveryFeeType { get; set; }

    public decimal? SellerDiscountedPrice { get; set; }

    /// <summary>SELLER veya N11.</summary>
    public string? Sender { get; set; }

    public string? ProductOrigin { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? HsCode { get; set; }
}

public sealed class N11VariantAttribute
{
    public string? Name { get; set; }
    public string? Value { get; set; }
}

public sealed class N11PackageHistory
{
    /// <summary>Unix ms.</summary>
    public long? CreatedDate { get; set; }
    public string? Status { get; set; }
}

// ══════════════════════════════════════════════════════════════
// Ürün (GET /ms/product-query)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// n11 satıcı ürün sorgulama sonucu (Spring sayfa yapısı).
/// </summary>
public sealed class N11ProductPage
{
    public List<N11Product> Content { get; set; } = [];
    public long? TotalElements { get; set; }
    public int? TotalPages { get; set; }
    public int? Number { get; set; }
    public int? Size { get; set; }
    public int? NumberOfElements { get; set; }

    [JsonPropertyName("first")]
    public bool? IsFirst { get; set; }

    [JsonPropertyName("last")]
    public bool? IsLast { get; set; }

    [JsonPropertyName("empty")]
    public bool? IsEmpty { get; set; }
}

public sealed class N11Product
{
    public long? N11ProductId { get; set; }
    public long? SellerId { get; set; }
    public string? SellerNickname { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? StockCode { get; set; }

    public string? Title { get; set; }
    public string? Description { get; set; }
    public long? CategoryId { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? ProductMainId { get; set; }

    public string? Status { get; set; }
    public string? SaleStatus { get; set; }
    public int? PreparingDay { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? ShipmentTemplate { get; set; }

    public int? MaxPurchaseQuantity { get; set; }
    public List<JsonElement>? CustomTextOptions { get; set; }
    public long? CatalogId { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Barcode { get; set; }

    public long? GroupId { get; set; }
    public string? CurrencyType { get; set; }
    public decimal? SalePrice { get; set; }
    public decimal? ListPrice { get; set; }
    public int? Quantity { get; set; }
    public List<N11ProductAttribute> Attributes { get; set; } = [];
    public List<string> ImageUrls { get; set; } = [];
    public decimal? VatRate { get; set; }
    public decimal? CommissionRate { get; set; }
    public string? Sender { get; set; }
}

public sealed class N11ProductAttribute
{
    public long? AttributeId { get; set; }
    public string? AttributeName { get; set; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? AttributeValue { get; set; }
}

// ══════════════════════════════════════════════════════════════
// Ürün task (fiyat/stok güncelleme + task detayı)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Fiyat/stok güncellemesi sonucu; <see cref="Id"/> ile task detayı sorgulanır.
/// </summary>
public sealed class N11ProductTaskResponse
{
    public long? Id { get; set; }

    /// <summary>SKU_UPDATE, PRODUCT_UPDATE, PRODUCT_CREATE, PRODUCT_DELETE.</summary>
    public string? Type { get; set; }

    /// <summary>IN_QUEUE veya REJECT.</summary>
    public string? Status { get; set; }

    public List<string> Reasons { get; set; } = [];
}

public sealed class N11TaskDetailResponse
{
    public long? TaskId { get; set; }
    public N11TaskSkuPage? Skus { get; set; }
    public string? CreatedDate { get; set; }
    public string? ModifiedDate { get; set; }

    /// <summary>PROCESSED (tamamlandı), IN_QUEUE (sürüyor), REJECT (işlenmedi).</summary>
    public string? Status { get; set; }
}

public sealed class N11TaskSkuPage
{
    public List<N11TaskSkuResult> Content { get; set; } = [];
    public long? TotalElements { get; set; }
    public int? TotalPages { get; set; }
    public int? Number { get; set; }
    public int? Size { get; set; }

    [JsonPropertyName("last")]
    public bool? IsLast { get; set; }
}

public sealed class N11TaskSkuResult
{
    public long? TaskId { get; set; }
    public long? OwnerId { get; set; }

    /// <summary>Ürünün stok kodu.</summary>
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? ItemCode { get; set; }

    /// <summary>SUCCESS veya FAIL.</summary>
    public string? Status { get; set; }

    public N11TaskSku? Sku { get; set; }
    public List<string> Reasons { get; set; } = [];
}

public sealed class N11TaskSku
{
    public decimal? SalePrice { get; set; }
    public decimal? ListPrice { get; set; }
    public string? CurrencyType { get; set; }
    public int? Stock { get; set; }
    public List<string> Reasons { get; set; } = [];
}

// ══════════════════════════════════════════════════════════════
// Kategori (GET /cdn/categories)
// ══════════════════════════════════════════════════════════════

public sealed class N11CategoryTree
{
    public List<N11Category> Categories { get; set; } = [];
}

public sealed class N11Category
{
    public long Id { get; set; }
    public long? ParentId { get; set; }
    public string? Name { get; set; }

    /// <summary>null ise kategori en alt kırılımdır; ürün yalnızca en alt kırılıma yüklenir.</summary>
    public List<N11Category>? SubCategories { get; set; }
}

/// <summary>
/// Kategori aramasında dönen düz kayıt; <see cref="Path"/> kök kategoriden itibaren tam yoldur.
/// </summary>
public sealed record N11CategoryMatch(long Id, long? ParentId, string Name, string Path, bool IsLeaf);

// ══════════════════════════════════════════════════════════════
// SOAP yanıtları (soru, iade, fatura linki)
// ══════════════════════════════════════════════════════════════

public sealed record N11PagingData(int? CurrentPage, int? PageSize, long? TotalCount, int? PageCount);

public sealed record N11QuestionListResponse(List<N11Question> Questions, N11PagingData? Paging);

public sealed record N11Question(
    long? Id,
    long? ProductId,
    string? ProductTitle,
    string? QuestionSubject,
    string? Question,
    string? Answer);

/// <summary>
/// Soru detayı; müşteri adı ve e-postası yalnızca detayda döner.
/// </summary>
public sealed record N11QuestionDetail(
    long? QuestionId,
    long? ProductId,
    string? ProductTitle,
    string? ProductStatus,
    string? QuestionSubject,
    string? Question,
    string? Answer,
    string? FullName,
    string? Email,
    string? Status,
    string? QuestionDate,
    string? AnsweredDate,
    string? SellerExpose,
    string? BuyerExpose);

public sealed record N11ClaimListResponse(List<N11Claim> Claims, N11PagingData? Paging);

/// <summary>
/// n11 iade talebi. Tarihler n11'in döndüğü biçimde (dd/MM/yyyy) metin olarak tutulur.
/// </summary>
public sealed record N11Claim(
    long? ClaimReturnId,
    string? Status,
    string? Executer,
    string? ReturnReasonType,
    string? ReturnReasonDescription,
    string? OrderNumber,
    string? ShipmentMethod,
    string? BundleName,
    string? SellerCampaignNumber,
    string? RequestDate,
    string? PendingRequestDate,
    string? PendedDate,
    string? CancelledDate,
    string? DeniedDate,
    string? ApprovedDate,
    string? SellerShipmentCompany,
    string? SellerTrackingNumber,
    string? ProductId,
    string? ProductName,
    string? AttributesNames,
    string? Quantity,
    decimal? UnitPrice,
    decimal? FinalPrice,
    string? ShipmentCompany,
    string? TrackingNumber,
    string? DeliveryFeeType,
    string? CampaignNumber,
    string? BuyerPhone,
    string? BuyerEmail,
    string? BuyerName,
    string? PaymentDate,
    long? SkuId,
    string? ApprovalRemainingTime,
    string? Sender);

/// <summary>
/// İade ret / erteleme nedeni.
/// </summary>
public sealed record N11ReasonType(long? Id, string? Value);

/// <summary>
/// Gövdesi yalnızca sonuç durumu olan n11 yazma işlemlerinin cevabı.
/// </summary>
public sealed record N11OperationResponse(bool IsSuccess, string Operation);

public sealed record N11InvoiceLinkResponse(string? OrderNumber, string? Url, string? InvoiceNumber, long? InvoiceDateTime);
