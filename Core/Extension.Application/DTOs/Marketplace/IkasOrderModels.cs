using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

// Eksik durum kodu yanıtın tamamının okunamamasına (boş sipariş listesine) yol açar; ikas yeni kod eklerse buraya da
// eklenir. Sayısal değerler kaymasın diye yeni kodlar sona yazılır.
public enum OrderPackageFulfillStatusEnum
{
    CANCELLED,
    CANCEL_REJECTED,
    CANCEL_REQUESTED,
    DELIVERED,
    ERROR,
    FULFILLED,
    READY_FOR_PICK_UP,
    READY_FOR_SHIPMENT,
    REFUNDED,
    REFUND_REJECTED,
    REFUND_REQUESTED,
    REFUND_REQUEST_ACCEPTED,
    UNABLE_TO_DELIVER,
    PLANNED,
    RETURN_DELIVERED,
    RETURN_IN_TRANSIT,
    RETURN_PARCEL_WAITING,
    RETURN_REJECTED,
    WAITING_FOR_PACKAGING
}

public enum OrderStatusEnum
{
    CANCELLED,
    CREATED,
    DRAFT,
    PARTIALLY_CANCELLED,
    PARTIALLY_REFUNDED,
    REFUNDED,
    REFUND_REJECTED,
    REFUND_REQUESTED,
    WAITING_UPSELL_ACTION
}

public enum OrderShippingMethodEnum
{
    CLICK_AND_COLLECT,
    DIGITAL_DELIVERY,
    NO_SHIPMENT,
    SHIPMENT
}

public enum OrderPaymentStatusEnum
{
    FAILED,
    OVER_PAID,
    PAID,
    PARTIALLY_PAID,
    REFUNDED,
    WAITING
}

public enum OrderLineItemStatusEnum
{
    CANCELLED,
    CANCEL_REJECTED,
    CANCEL_REQUESTED,
    CREATED,
    DELIVERED,
    FULFILLED,
    PARTIALLY_CANCELLED,
    PARTIALLY_DELIVERED,
    PARTIALLY_FULFILLED,
    PARTIALLY_REFUNDED,
    REFUNDED,
    REFUND_REJECTED,
    REFUND_REQUESTED,
    REFUND_REQUEST_ACCEPTED,
    UNABLE_TO_DELIVER,
    UNFULFILLED,
    PLANNED,
    RETURN_DELIVERED,
    RETURN_IN_TRANSIT,
    RETURN_PARCEL_WAITING,
    RETURN_REJECTED,
    WAITING_FOR_PACKAGING
}

public sealed record IkasOrderPackageStatusOption(
    string Code,
    string Name);

public sealed record IkasOrderStatusOption(
    string Code,
    string Name);

public sealed record IkasOrderPaymentStatusOption(
    string Code,
    string Name);

public sealed record IkasOrderInvoiceSyncItem(
    string OrderNumber,
    string OrderId);

public sealed record IkasTokenResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; init; } = string.Empty;

    [JsonPropertyName("token_type")]
    public string TokenType { get; init; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; init; }
}

public sealed class IkasOrderResponse
{
    public IkasOrderResponseData? Data { get; set; }
}

public sealed class IkasOrderResponseData
{
    public IkasOrderPagination? ListOrder { get; set; }
}

public sealed class IkasOrderPagination
{
    public bool HasNext { get; set; }
    public int Page { get; set; }
    public int Limit { get; set; }
    public int Count { get; set; }
    public List<IkasOrder> Data { get; set; } = [];
}

/// <summary>
/// Mağazanın sipariş etiketi (ikas panelinde siparişe eklenen etiket, örn. "Değişim"); siparişte yalnız kimliği gelir (<see cref="IkasOrder.OrderTagIds"/>).
/// </summary>
public sealed record IkasOrderTagResponse(string Id, string Name);

/// <summary>
/// listOrder sorgusunun sayfalı sonucu; TotalCount toplam eşleşen sipariş sayısıdır.
/// </summary>
public sealed record IkasOrderPage(
    List<IkasOrder> Orders,
    bool HasNext,
    int Page,
    int Limit,
    int TotalCount);

public sealed class IkasOrder
{
    public string Id { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;
    public OrderStatusEnum Status { get; set; }
    public string? CancelReason { get; set; }
    public long? CancelledAt { get; set; }
    public long CreatedAt { get; set; }
    public long OrderedAt { get; set; }
    public long? DueDate { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public string? CustomerId { get; set; }
    public double? CustomerOrderCount { get; set; }
    public string OrderPackageStatus { get; set; } = string.Empty;
    public OrderPaymentStatusEnum? OrderPaymentStatus { get; set; }
    public decimal? TotalFinalPrice { get; set; }
    public decimal? TotalPrice { get; set; }
    public IkasOrderSalesChannel? SalesChannel { get; set; }
    public OrderShippingMethodEnum? ShippingMethod { get; set; }
    public string? Note { get; set; }
    public bool? IsGiftPackage { get; set; }
    public string? GiftPackageNote { get; set; }
    public List<IkasOrderGiftPackageLine> GiftPackageLines { get; set; } = [];
    public List<IkasOrderShippingLine> ShippingLines { get; set; } = [];
    public IkasOrderAddress? BillingAddress { get; set; }
    public IkasOrderAddress? ShippingAddress { get; set; }
    public List<IkasOrderPackage> OrderPackages { get; set; } = [];
    public IkasOrderCustomer? Customer { get; set; }
    public List<IkasOrderLineItem> OrderLineItems { get; set; } = [];
    public List<IkasOrderPaymentMethod> PaymentMethods { get; set; } = [];
    public List<Invoice> Invoices { get; set; } = [];
    public List<string> OrderTagIds { get; set; } = [];

    // Aşağıdakiler AI Sohbet'in sipariş okumaları için (2026-12-19). ikas boş alanı null gönderebildiği için listeler null
    // olabilir; kod alanları enum değil metindir: ikas yeni kod eklerse yanıtın tamamı okunamaz hâle gelmesin.
    public string? CouponCode { get; set; }

    /// <summary>Siparişe uygulanan indirim / ek ücretler (kampanya, kupon, elle indirim).</summary>
    public List<IkasOrderAdjustment>? OrderAdjustments { get; set; }

    /// <summary>İadeler ve sonradan eklenen ürünler yansıtılmış genel toplam.</summary>
    public decimal? NetTotalFinalPrice { get; set; }

    public long? PaidAt { get; set; }
    public long? DeliveredAt { get; set; }
    public double? ItemCount { get; set; }
    public List<IkasOrderTaxLine>? TaxLines { get; set; }

    /// <summary>Siparişi kim oluşturdu: CUSTOMER, ADMIN (mağaza), UPSELL.</summary>
    public string? CreatedBy { get; set; }

    public IkasOrderNamedRef? StockLocation { get; set; }
    public IkasOrderNamedRef? Storefront { get; set; }

    /// <summary>ikasPOS'ta siparişin şubesi ve personeli.</summary>
    public IkasOrderNamedRef? Branch { get; set; }
    public IkasOrderStaff? Staff { get; set; }

    public List<IkasOrderNamedRef>? CustomerGroups { get; set; }
    public List<IkasOrderNamedRef>? CustomerSegments { get; set; }
    public List<IkasOrderAmountLine>? GiftCardLines { get; set; }
    public List<IkasOrderAmountLine>? LoyaltyLines { get; set; }
}

public sealed class IkasOrderAdjustment
{
    public string? Name { get; set; }

    /// <summary>DECREMENT (indirim) ya da INCREMENT (ek ücret).</summary>
    public string? Type { get; set; }

    public decimal Amount { get; set; }

    /// <summary>AMOUNT (tutar) ya da RATIO (yüzde).</summary>
    public string? AmountType { get; set; }

    public string? CampaignType { get; set; }
}

public sealed class IkasOrderTaxLine
{
    public decimal Price { get; set; }
    public double Rate { get; set; }
}

public sealed class IkasOrderNamedRef
{
    public string? Id { get; set; }
    public string? Name { get; set; }
}

public sealed class IkasOrderStaff
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
}

public sealed class IkasOrderAmountLine
{
    public decimal Amount { get; set; }
}

public sealed class Invoice
{
    public string Id { get; set; } = string.Empty;
    public string AppId { get; set; } = string.Empty;
    public string AppName { get; set; } = string.Empty;

    /// <summary>Faturanın siparişe eklendiği an (unix ms).</summary>
    public long? CreatedAt { get; set; }

    public bool? HasPdf { get; set; }
    public object? InvoiceData { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string StoreAppId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
}

public sealed class IkasOrderGiftPackageLine
{
    public bool? IsRefunded { get; set; }
    public decimal Price { get; set; }
    public string? PriceListId { get; set; }
    public decimal? TaxValue { get; set; }
}

public sealed class IkasOrderShippingLine
{
    public decimal FinalPrice { get; set; }
    public bool? IsRefunded { get; set; }
    public PaymentMethodTypeEnum? PaymentMethod { get; set; }
    public decimal Price { get; set; }
    public string? PriceListId { get; set; }
    public string? ShippingSettingsId { get; set; }
    public string? ShippingZoneRateId { get; set; }
    public decimal? TaxValue { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
}

public sealed class IkasOrderSalesChannel
{
    public string Id { get; set; } = string.Empty;
    public string? Name { get; set; }
    public double? Type { get; set; }
}

public enum PaymentMethodTypeEnum
{
    APP_PAYMENT,
    BANK_REDIRECT,
    BUY_ONLINE_PAY_AT_STORE,
    CASH,
    CASH_ON_DELIVERY,
    CREDIT_CARD,
    CREDIT_CARD_ON_DELIVERY,
    DIRECT_DEBIT,
    GIFT_CARD,
    MONEY_ORDER,
    OTHER,
    PAY_LATER,
    SLICE_IT,
    WALLET,
    STORE_CREDIT
}

public sealed class IkasOrderPaymentMethod
{
    public string? PaymentGatewayCode { get; set; }
    public string? PaymentGatewayId { get; set; }
    public string? PaymentGatewayName { get; set; }
    public decimal Price { get; set; }
    public PaymentMethodTypeEnum Type { get; set; }
}

public sealed class IkasOrderAddress
{
    public string? Id { get; set; }
    public string AddressLine1 { get; set; } = string.Empty;
    public string? AddressLine2 { get; set; }
    public IkasOrderAddressRef? City { get; set; }
    public string? Company { get; set; }
    public IkasOrderAddressRef? Country { get; set; }
    public IkasOrderAddressRef? District { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string? IdentityNumber { get; set; }
    public bool IsDefault { get; set; }
    public string LastName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? PostalCode { get; set; }
    public IkasOrderAddressRef? Region { get; set; }
    public IkasOrderAddressRef? State { get; set; }
    public string? TaxNumber { get; set; }
    public string? TaxOffice { get; set; }
}

public sealed class IkasOrderAddressRef
{
    public string? Id { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? Iso2 { get; set; }
    public string? Iso3 { get; set; }
}

public sealed class IkasOrderPackage
{
    public string Id { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public string? Note { get; set; }
    public List<string> OrderLineItemIds { get; set; } = [];
    public OrderPackageFulfillStatusEnum? OrderPackageFulfillStatus { get; set; }
    public string? OrderPackageNumber { get; set; }
    public string? SourceId { get; set; }
    public string? StockLocationId { get; set; }
    public IkasTrackingInfoDetail? TrackingInfo { get; set; }

    /// <summary>İade paketini kim açtı: APP, AUTO_CANCEL, FIRSAT, MERCHANT (metin; ikas yeni kod ekleyebilir).</summary>
    public string? RefundSource { get; set; }
}

public sealed class IkasTrackingInfoDetail
{
    public string? Barcode { get; set; }
    public string? CargoCompany { get; set; }
    public string? CargoCompanyId { get; set; }
    public bool? IsSendNotification { get; set; }
    public string? TrackingLink { get; set; }
    public string? TrackingNumber { get; set; }
    public string? ShippingLabelImage { get; set; }
}

public sealed class IkasOrderCustomer
{
    public string? Id { get; set; }
    public string? Email { get; set; }
    public string? FirstName { get; set; }
    public string? FullName { get; set; }
    public bool? IsGuestCheckout { get; set; }
    public string? LastName { get; set; }
    public bool? NotificationsAccepted { get; set; }
    public string? Phone { get; set; }
    public string? PreferredLanguage { get; set; }
}

public sealed class IkasOrderLineItem
{
    public string Id { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal? Price { get; set; }
    public decimal? FinalPrice { get; set; }

    /// <summary>Satırın KDV oranı (yüzde, örn. 20).</summary>
    public double? TaxValue { get; set; }

    public OrderLineItemStatusEnum? Status { get; set; }
    public IkasOrderVariant? Variant { get; set; }

    /// <summary>Satır durumunun son değiştiği an (unix ms): iptal / iade / teslim tarihi.</summary>
    public long? StatusUpdatedAt { get; set; }

    /// <summary>Satıra uygulanan indirim (kampanya nedeni ile).</summary>
    public IkasOrderLineDiscount? Discount { get; set; }

    /// <summary>Müşterinin seçtiği ürün seçenekleri (isim yazdırma, hediye notu vb.).</summary>
    public List<IkasOrderLineOption>? Options { get; set; }
}

public sealed class IkasOrderLineDiscount
{
    public decimal Amount { get; set; }

    /// <summary>AMOUNT (tutar) ya da RATIO (yüzde).</summary>
    public string? AmountType { get; set; }

    public string? Reason { get; set; }
}

public sealed class IkasOrderLineOption
{
    public string? Name { get; set; }
    public List<IkasOrderLineOptionValue>? Values { get; set; }
}

public sealed class IkasOrderLineOptionValue
{
    public string? Value { get; set; }
}

public sealed class IkasOrderVariant
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Varyantın ürünü (listProduct'taki ürün numarası).</summary>
    public string? ProductId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public List<string> BarcodeList { get; set; } = [];

    /// <summary>Varyantın KDV oranı (yüzde); satırda oran yoksa bu okunur.</summary>
    public double? TaxValue { get; set; }

    /// <summary>Varyant değerleri (Renk: Siyah, Beden: M ...).</summary>
    public List<IkasOrderVariantValue>? VariantValues { get; set; }

    // Kategoriler okunmaz: üründe 15'e kadar kategori var, sipariş yanıtını en çok büyüten alan; ürün aracında gelir.
    public IkasOrderNamedRef? Brand { get; set; }

    /// <summary>Sipariş anındaki fiyat listeleri; alış fiyatı (<c>buyPrice</c>) kâr hesabı içindir.</summary>
    public List<IkasOrderVariantPrice>? Prices { get; set; }
}

public sealed class IkasOrderVariantPrice
{
    public decimal? BuyPrice { get; set; }
}

public sealed class IkasOrderVariantValue
{
    public string? VariantTypeName { get; set; }
    public string? VariantValueName { get; set; }
}

public sealed class IkasProductResponse
{
    public IkasProductResponseData? Data { get; set; }
}

public sealed class IkasProductResponseData
{
    public IkasProductPagination? ListProduct { get; set; }
    public ProductStockLocationPaginationResponse? ListProductStockLocation { get; set; }
    public List<StockLocation>? ListStockLocation { get; set; }
    public IkasProduct? SaveProduct { get; set; }
    public string? BulkUpdateProducts { get; set; }
    public bool? SaveProductStockLocations { get; set; }
    public bool? SaveVariantPrices { get; set; }
}

public sealed class IkasProductPagination
{
    public bool HasNext { get; set; }
    public int Page { get; set; }
    public int Limit { get; set; }
    public int Count { get; set; }
    public List<IkasProduct> Data { get; set; } = [];
}

public enum ProductTypeEnum
{
    BUNDLE,
    DIGITAL,
    MEMBERSHIP,
    PHYSICAL
}

public enum CategoryProductsOrderTypeEnum
{
    BEST_SELLER,
    HIGHEST_DISCOUNT_RATIO,
    HIGHEST_PRICE,
    LOWEST_DISCOUNT_RATIO,
    LOWEST_PRICE,
    MANUALLY,
    NAME_ASC,
    NAME_DESC,
    NEWEST,
    OLDEST
}

public enum SalesChannelStatusEnum
{
    HIDDEN,
    VISIBLE
}

public sealed class IkasProduct
{
    public string Id { get; set; } = string.Empty;
    public List<ProductAttributeValue> Attributes { get; set; } = [];
    public ProductBaseUnitModel? BaseUnit { get; set; }
    public SimpleProductBrand? Brand { get; set; }
    public string? BrandId { get; set; }
    public List<SimpleCategory> Categories { get; set; } = [];
    public List<string> CategoryIds { get; set; } = [];
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<string> DynamicPriceListIds { get; set; } = [];
    public string? GoogleTaxonomyId { get; set; }
    public string? GroupVariantsByVariantTypeId { get; set; }
    public List<string> HiddenSalesChannelIds { get; set; } = [];
    public double? MaxQuantityPerCart { get; set; }
    public HTMLMetaData? MetaData { get; set; }
    public string? ProductOptionSetId { get; set; }
    public List<ProductVariantType> ProductVariantTypes { get; set; } = [];
    public string? ProductVolumeDiscountId { get; set; }
    public List<string> SalesChannelIds { get; set; } = [];
    public string? ShortDescription { get; set; }
    public List<string> TagIds { get; set; } = [];
    public List<SimpleProductTag> Tags { get; set; } = [];
    public double? TotalStock { get; set; }
    public List<ProductTranslation> Translations { get; set; } = [];
    public ProductTypeEnum Type { get; set; }
    public List<IkasProductVariant> Variants { get; set; } = [];
    public string? VendorId { get; set; }
    public double? Weight { get; set; }
}

public sealed class ProductAttributeValue
{
    public List<string> ImageIds { get; set; } = [];
    public string? ProductAttributeId { get; set; }
    public string? ProductAttributeOptionId { get; set; }
    public string? Value { get; set; }
}

public sealed class ProductBaseUnitModel
{
    public string? Id { get; set; }
    public string? Name { get; set; }
}

public sealed class SimpleProductBrand
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public sealed class SimpleCategory
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ParentId { get; set; }
}

public sealed class ProductVariantType
{
    public double Order { get; set; }
    public string VariantTypeId { get; set; } = string.Empty;
    public List<string> VariantValueIds { get; set; } = [];
}

public sealed class SimpleProductTag
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public sealed class ProductTranslation
{
    public string? Description { get; set; }
    public string Locale { get; set; } = string.Empty;
    public string? Name { get; set; }
}

public sealed class ProductTag
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<ProductTagTranslation> Translations { get; set; } = [];
}

public sealed class ProductTagTranslation
{
    public string Locale { get; set; } = string.Empty;
    public string? Name { get; set; }
}

public sealed class Category
{
    public string Id { get; set; } = string.Empty;
    public List<string> CategoryPath { get; set; } = [];
    public List<CategoryPathItem> CategoryPathItems { get; set; } = [];
    public List<CategoryCondition> Conditions { get; set; } = [];
    public string? Description { get; set; }
    public string? ImageId { get; set; }
    public bool? IsAutomated { get; set; }
    public HTMLMetaData? MetaData { get; set; }
    public string Name { get; set; } = string.Empty;
    public CategoryProductsOrderTypeEnum? OrderType { get; set; }
    public string? ParentId { get; set; }
    public List<string> SalesChannelIds { get; set; } = [];
    public List<CategorySalesChannel> SalesChannels { get; set; } = [];
    public bool? ShouldMatchAllConditions { get; set; }
    public List<CategoryTranslation> Translations { get; set; } = [];
}

public sealed class CategoryPathItem
{
    public string Id { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageId { get; set; }
    public bool? IsAutomated { get; set; }
    public HTMLMetaData? MetaData { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<CategoryTranslation> Translations { get; set; } = [];
}

public sealed class CategoryCondition
{
    public string ConditionType { get; set; } = string.Empty;
    public string? Method { get; set; }
    public List<string> ValueList { get; set; } = [];
}

public sealed class HTMLMetaData
{
    public string Id { get; set; } = string.Empty;
    public List<string> Canonicals { get; set; } = [];
    public string? Description { get; set; }
    public bool? DisableIndex { get; set; }
    public List<HTMLMetaDataOverride> MetadataOverrides { get; set; } = [];
    public string? PageTitle { get; set; }
    public string? RedirectTo { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string? TargetId { get; set; }
    public string? TargetType { get; set; }
    public List<HTMLMetaDataTranslation> Translations { get; set; } = [];
}

public sealed class HTMLMetaDataOverride
{
    public string? Key { get; set; }
    public string? Value { get; set; }
}

public sealed class HTMLMetaDataTranslation
{
    public string Locale { get; set; } = string.Empty;
    public string? PageTitle { get; set; }
    public string? Description { get; set; }
    public string? Slug { get; set; }
}

public sealed class CategorySalesChannel
{
    public string Id { get; set; } = string.Empty;
    public SalesChannelStatusEnum Status { get; set; }
}

public sealed class CategoryTranslation
{
    public string? Description { get; set; }
    public string Locale { get; set; } = string.Empty;
    public string? Name { get; set; }
}

public sealed class IkasProductVariant
{
    public string Id { get; set; } = string.Empty;
    public List<ProductAttributeValue> Attributes { get; set; } = [];
    public string Sku { get; set; } = string.Empty;
    public string? Name { get; set; }
    public List<string> BarcodeList { get; set; } = [];
    public BundleSettingsModel? BundleSettings { get; set; }
    public string? FileId { get; set; }
    public string? HsCode { get; set; }
    public List<ProductImage> Images { get; set; } = [];
    public bool IsActive { get; set; }
    public List<ProductPrice> Prices { get; set; } = [];
    public bool? SellIfOutOfStock { get; set; }
    public List<ProductStockLocation> Stocks { get; set; } = [];
    public VariantUnitModel? Unit { get; set; }
    public List<VariantValueRelation> VariantValueIds { get; set; } = [];
    public double? Weight { get; set; }
}

public sealed class BundleSettingsModel
{
    public double? MaxBundleQuantity { get; set; }
    public double? MinBundleQuantity { get; set; }
    public List<BundleProductModel> Products { get; set; } = [];
}

public sealed class BundleProductModel
{
    public string Id { get; set; } = string.Empty;
    public bool? AddToBundleBasePrice { get; set; }
    public double? DiscountRatio { get; set; }
    public List<string> FilteredVariantIds { get; set; } = [];
    public double? MaxQuantity { get; set; }
    public double? MinQuantity { get; set; }
    public double Order { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public double Quantity { get; set; }
}

public sealed class ProductImage
{
    public string? FileName { get; set; }
    public string? ImageId { get; set; }
    public bool IsMain { get; set; }
    public bool? IsVideo { get; set; }
    public double Order { get; set; }
}

public sealed class ProductPrice
{
    public double? BuyPrice { get; set; }
    public string? Currency { get; set; }
    public string? CurrencyCode { get; set; }
    public string? CurrencySymbol { get; set; }
    public double? DiscountPrice { get; set; }
    public string? PriceListId { get; set; }
    public double SellPrice { get; set; }
}

public sealed class ProductStockLocation
{
    public string Id { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public double StockCount { get; set; }
    public string StockLocationId { get; set; } = string.Empty;
    public string VariantId { get; set; } = string.Empty;
}

public sealed class ProductStockLocationPaginationResponse
{
    public bool HasNext { get; set; }
    public int Page { get; set; }
    public int Limit { get; set; }
    public int Count { get; set; }
    public List<ProductStockLocation> Data { get; set; } = [];
}

public sealed class StockLocation
{
    public string Id { get; set; } = string.Empty;
    public StockLocationAddress? Address { get; set; }
    public StockLocationDeliveryTimeEnum? DeliveryTime { get; set; }
    public string? Description { get; set; }
    public bool? IsRemindOutOfStockEnabled { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<string> OutOfStockMailList { get; set; } = [];
    public StockLocationTypeEnum? Type { get; set; }
}

public sealed class StockLocationAddress
{
    public string? Address { get; set; }
    public StockLocationAddressCity? City { get; set; }
    public StockLocationAddressCountry? Country { get; set; }
    public StockLocationAddressDistrict? District { get; set; }
    public string? Phone { get; set; }
    public string? PostalCode { get; set; }
    public StockLocationAddressState? State { get; set; }
}

public sealed class StockLocationAddressCity
{
    public string? Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class StockLocationAddressCountry
{
    public string? Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class StockLocationAddressDistrict
{
    public string? Id { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
}

public sealed class StockLocationAddressState
{
    public string? Id { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
}

public enum StockLocationDeliveryTimeEnum
{
    TWO_IN_FOUR_DAYS,
    WITHIN_FOUR_HOURS,
    WITHIN_ONE_HOUR,
    WITHIN_PLUS_FIVE_DAYS,
    WITHIN_TWENTY_FOUR_HOURS,
    WITHIN_TWO_HOURS
}

public enum StockLocationTypeEnum
{
    PHYSICAL,
    VIRTUAL
}

public enum ProductUnitTypeEnum
{
    PIECE,
    WEIGHT,
    VOLUME,
    LENGTH,
    AREA,
    UNKNOWN
}

public sealed class VariantUnitModel
{
    public double? Amount { get; set; }
    public ProductUnitTypeEnum Type { get; set; }
}

public sealed class VariantValueRelation
{
    public string VariantTypeId { get; set; } = string.Empty;
    public string VariantValueId { get; set; } = string.Empty;
}

public sealed class IkasPackAndShipResponse
{
    public IkasPackAndShipResponseData? Data { get; set; }
}

public sealed class IkasPackAndShipResponseData
{
    public IkasCallAuthorizedAppActionResult? CallAuthorizedAppAction { get; set; }
}

public sealed class IkasCallAuthorizedAppActionResult
{
    public string? ActionIFrameUrl { get; set; }
    public string? ActionRunId { get; set; }
    public bool Success { get; set; }
}

public record IkasNebimTransferResult(
    string OrderId,
    string OrderNumber,
    bool IsSuccess,
    string NebimOrderNumber,
    string ErrorMessage);

public record IkasOrderForTransferNebimResult(
    IkasOrder Order,
    bool? IsInNebim,
    string NebimOrderNumber,
    bool? IsErpCancelOrder,
    bool? IsInvoiced);
