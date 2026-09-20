using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol iade talebi (claim) listesi response modeli (getClaims).
/// </summary>
public sealed class TrendyolClaimResponse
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
    public List<TrendyolClaim> Content { get; set; } = [];
}

public sealed class TrendyolClaim
{
    /// <summary>İade paketi id'si; claimId ile aynı değerdir.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("claimId")]
    public string? ClaimId { get; set; }

    /// <summary>1: TR core, 25: luxury kanalından gelen sipariş.</summary>
    [JsonPropertyName("channelId")]
    public int? ChannelId { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("orderDate")]
    public long? OrderDate { get; set; }

    [JsonPropertyName("claimDate")]
    public long? ClaimDate { get; set; }

    [JsonPropertyName("lastModifiedDate")]
    public long? LastModifiedDate { get; set; }

    /// <summary>Trendyol Yurt Dışı Aracılığı siparişlerinde "DSM Grup Danışmanlık" döner.</summary>
    [JsonPropertyName("customerFirstName")]
    public string? CustomerFirstName { get; set; }

    /// <summary>Trendyol Yurt Dışı Aracılığı siparişlerinde "İletişim ve Satış Ticaret A.Ş." döner.</summary>
    [JsonPropertyName("customerLastName")]
    public string? CustomerLastName { get; set; }

    // Değer long sınırını aşabilir (örn. 20 hane) ve bazı kayıtlarda metin olarak gelir.
    [JsonPropertyName("cargoTrackingNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoTrackingNumber { get; set; }

    [JsonPropertyName("cargoTrackingLink")]
    public string? CargoTrackingLink { get; set; }

    [JsonPropertyName("cargoSenderNumber")]
    public string? CargoSenderNumber { get; set; }

    [JsonPropertyName("cargoProviderName")]
    public string? CargoProviderName { get; set; }

    [JsonPropertyName("orderShipmentPackageId")]
    public long? OrderShipmentPackageId { get; set; }

    [JsonPropertyName("orderOutboundPackageId")]
    public long? OrderOutboundPackageId { get; set; }

    /// <summary>Değişim sonucu müşteriye gönderilen yeni paket; değişim yoksa null.</summary>
    [JsonPropertyName("replacementOutboundpackageinfo")]
    public TrendyolClaimReplacementPackageInfo? ReplacementOutboundPackageInfo { get; set; }

    /// <summary>Reddedilen iadenin müşteriye geri gönderildiği paket; red yoksa null.</summary>
    [JsonPropertyName("rejectedPackageInfo")]
    public TrendyolClaimRejectedPackageInfo? RejectedPackageInfo { get; set; }

    /// <summary>Türkiye Marketplace için her zaman null döner.</summary>
    [JsonPropertyName("sellerOtp")]
    public string? SellerOtp { get; set; }

    /// <summary>Türkiye Marketplace için her zaman null döner.</summary>
    [JsonPropertyName("sellerDeliveryMethod")]
    public string? SellerDeliveryMethod { get; set; }

    [JsonPropertyName("sellerCollectionPointDetails")]
    public TrendyolClaimCollectionPointDetails? SellerCollectionPointDetails { get; set; }

    [JsonPropertyName("items")]
    public List<TrendyolClaimItemGroup> Items { get; set; } = [];
}

/// <summary>
/// Değişim (replacement) için müşteriye gönderilen paket bilgisi.
/// </summary>
public sealed class TrendyolClaimReplacementPackageInfo
{
    [JsonPropertyName("cargoTrackingNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoTrackingNumber { get; set; }

    [JsonPropertyName("cargoProviderName")]
    public string? CargoProviderName { get; set; }

    [JsonPropertyName("cargoSenderNumber")]
    public string? CargoSenderNumber { get; set; }

    [JsonPropertyName("cargoTrackingLink")]
    public string? CargoTrackingLink { get; set; }

    /// <summary>Değişim paket id'si.</summary>
    [JsonPropertyName("packageid")]
    public long? PackageId { get; set; }

    /// <summary>Pakete dahil iade kalemi id'leri (claimItems[].id).</summary>
    [JsonPropertyName("items")]
    public List<string> Items { get; set; } = [];
}

/// <summary>
/// Reddedilen iadenin müşteriye geri gönderim paketi.
/// </summary>
public sealed class TrendyolClaimRejectedPackageInfo
{
    [JsonPropertyName("cargoTrackingNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoTrackingNumber { get; set; }

    [JsonPropertyName("packageId")]
    public long? PackageId { get; set; }

    [JsonPropertyName("cargoProviderName")]
    public string? CargoProviderName { get; set; }

    [JsonPropertyName("cargoTrackingLink")]
    public string? CargoTrackingLink { get; set; }

    /// <summary>Pakete dahil iade kalemi id'leri (claimItems[].id).</summary>
    [JsonPropertyName("items")]
    public List<string> Items { get; set; } = [];

    [JsonPropertyName("shipmentAddress")]
    public TrendyolClaimShipmentAddress? ShipmentAddress { get; set; }

    /// <summary>Yalnızca 2013 (Ürün Müşteride) iade sebebiyle iade edilen paketlerde true; paket müşteriye geri gönderilemez.</summary>
    [JsonPropertyName("dontShipBack")]
    public bool? IsShipBackBlocked { get; set; }

    /// <summary>Türkiye Marketplace için her zaman null döner.</summary>
    [JsonPropertyName("sellerOtp")]
    public string? SellerOtp { get; set; }

    /// <summary>Türkiye Marketplace için her zaman null döner.</summary>
    [JsonPropertyName("sellerDeliveryMethod")]
    public string? SellerDeliveryMethod { get; set; }
}

public sealed class TrendyolClaimShipmentAddress
{
    [JsonPropertyName("address1")]
    public string? Address1 { get; set; }

    [JsonPropertyName("address2")]
    public string? Address2 { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("district")]
    public string? District { get; set; }
}

public sealed class TrendyolClaimCollectionPointDetails
{
    /// <summary>Türkiye Marketplace için her zaman null döner.</summary>
    [JsonPropertyName("collectionPointId")]
    public string? CollectionPointId { get; set; }
}

/// <summary>
/// Bir sipariş satırı ve o satıra bağlı iade kalemleri.
/// </summary>
public sealed class TrendyolClaimItemGroup
{
    [JsonPropertyName("orderLine")]
    public TrendyolClaimOrderLine? OrderLine { get; set; }

    [JsonPropertyName("claimItems")]
    public List<TrendyolClaimItem> ClaimItems { get; set; } = [];
}

public sealed class TrendyolClaimOrderLine
{
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("merchantSku")]
    public string? MerchantSku { get; set; }

    [JsonPropertyName("productColor")]
    public string? ProductColor { get; set; }

    [JsonPropertyName("productSize")]
    public string? ProductSize { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("vatBaseAmount")]
    public decimal? VatBaseAmount { get; set; }

    [JsonPropertyName("vatRate")]
    public decimal? VatRate { get; set; }

    [JsonPropertyName("salesCampaignId")]
    public long? SalesCampaignId { get; set; }

    [JsonPropertyName("productCategory")]
    public string? ProductCategory { get; set; }
}

public sealed class TrendyolClaimItem
{
    /// <summary>Onaylama isteğinde claimLineItemIdList'e yazılan değer.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("orderLineItemId")]
    public long? OrderLineItemId { get; set; }

    [JsonPropertyName("customerClaimItemReason")]
    public TrendyolClaimReason? CustomerClaimItemReason { get; set; }

    [JsonPropertyName("trendyolClaimItemReason")]
    public TrendyolClaimReason? TrendyolClaimItemReason { get; set; }

    [JsonPropertyName("claimItemStatus")]
    public TrendyolClaimItemStatus? ClaimItemStatus { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("customerNote")]
    public string? CustomerNote { get; set; }

    [JsonPropertyName("resolved")]
    public bool? IsResolved { get; set; }

    /// <summary>48 saat boyunca aksiyon alınmayan iadeler otomatik kabul edilir; bu durumda true.</summary>
    [JsonPropertyName("autoAccepted")]
    public bool? IsAutoAccepted { get; set; }

    /// <summary>Satıcı tarafından kabul edilen iadelerde true.</summary>
    [JsonPropertyName("acceptedBySeller")]
    public bool? IsAcceptedBySeller { get; set; }
}

public sealed class TrendyolClaimReason
{
    /// <summary>İade sebebi id'si (claimIssueReasonId); değerler <see cref="TrendyolClaimReasonId"/>'de.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("externalReasonId")]
    public long? ExternalReasonId { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }

    /// <summary>Id'nin tipli karşılığı; katalogda olmayan bir sebep gelirse null.</summary>
    [JsonIgnore]
    public TrendyolClaimReasonId? ReasonId
        => int.TryParse(Id, out var value) && System.Enum.IsDefined(typeof(TrendyolClaimReasonId), value)
            ? (TrendyolClaimReasonId)value
            : null;
}

public sealed class TrendyolClaimItemStatus
{
    /// <summary>Created, WaitingInAction, WaitingFraudCheck, Unresolved, Rejected, Accepted, Cancelled, InAnalysis.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

/// <summary>
/// Trendyol iade sebepleri kataloğu (customerClaimItemReason / trendyolClaimItemReason id değerleri).
/// Yorumdaki kaynak, sebebin müşteri tarafından mı Trendyol tarafından mı atandığını belirtir.
/// </summary>
public enum TrendyolClaimReasonId
{
    /// <summary>Sebep Yok (Trendyol)</summary>
    NoReason = 51,
    /// <summary>Depo Kayıp (Trendyol)</summary>
    WarehouseLost = 101,
    /// <summary>Çapraz Hatalı (Trendyol)</summary>
    CrossShipmentError = 151,
    /// <summary>Müşteri İade Kayıp (Trendyol)</summary>
    CustomerReturnLost = 201,
    /// <summary>Modelini beğenmedim (Müşteri)</summary>
    DislikedStyle = 251,
    /// <summary>Kusurlu ürün gönderildi (Müşteri)</summary>
    DefectiveProductSent = 301,
    /// <summary>Yanlış ürün gönderildi (Müşteri)</summary>
    WrongProductSent = 351,
    /// <summary>Vazgeçtim (Müşteri)</summary>
    ChangedMind = 401,
    /// <summary>Diğer (Müşteri)</summary>
    Other = 451,
    /// <summary>Bedeni küçük geldi (Müşteri)</summary>
    SizeTooSmall = 501,
    /// <summary>Bedeni büyük geldi (Müşteri)</summary>
    SizeTooLarge = 551,
    /// <summary>Ürün belirtilen özelliklere sahip değil (Müşteri)</summary>
    NotAsDescribed = 651,
    /// <summary>Yanlış sipariş verdim (Müşteri)</summary>
    OrderedByMistake = 701,
    /// <summary>Diğer - Fraud Kaynaklı (Trendyol)</summary>
    OtherFraud = 751,
    /// <summary>Kalitesini beğenmedim (Müşteri)</summary>
    DislikedQuality = 1651,
    /// <summary>Kargo Teslimatı Gecikmesi (Trendyol)</summary>
    CargoDeliveryDelay = 1701,
    /// <summary>Cezalı Onay (Trendyol)</summary>
    ApprovedWithPenalty = 2000,
    /// <summary>Cezasız Onay (Trendyol)</summary>
    ApprovedWithoutPenalty = 2001,
    /// <summary>Teknik Servis Desteği Gerekiyor (Trendyol)</summary>
    TechnicalServiceRequired = 2002,
    /// <summary>Kullanılmış Ürün Sebepli Red (Trendyol)</summary>
    RejectedAsUsed = 2003,
    /// <summary>Hijyenik Sebepli Red (Trendyol)</summary>
    RejectedForHygiene = 2004,
    /// <summary>Analiz sonucu üretimden kaynaklı sorun yok (Trendyol)</summary>
    AnalysisNoManufacturingDefect = 2005,
    /// <summary>Analiz Değişim (Trendyol)</summary>
    AnalysisReplacement = 2006,
    /// <summary>Analiz Tamirat (Trendyol)</summary>
    AnalysisRepair = 2007,
    /// <summary>Üründe adet/aksesuar eksiği (Trendyol)</summary>
    MissingQuantityOrAccessory = 2008,
    /// <summary>Firmaya ait olmayan ürün (Trendyol)</summary>
    NotSellersProduct = 2009,
    /// <summary>Tekrar Sevk (Trendyol)</summary>
    Reshipment = 2010,
    /// <summary>Satıcı Tarafından Aksiyona Çekilen (Trendyol)</summary>
    ActionedBySeller = 2011,
    /// <summary>İade Süresi Geçmiş (Trendyol)</summary>
    ReturnPeriodExpired = 2012,
    /// <summary>Ürün Müşteride (Trendyol); paket müşteriye geri gönderilemez, rejectedPackageInfo.dontShipBack true döner.</summary>
    ProductAtCustomer = 2013,
    /// <summary>Analize Gönder (Trendyol)</summary>
    SentToAnalysis = 2014,
    /// <summary>Teslim edilemeyen gönderi (Trendyol)</summary>
    UndeliverableShipment = 2015,
    /// <summary>Tazmin (Trendyol)</summary>
    Compensation = 2017,
    /// <summary>Daha iyi bir fiyat mevcut (Müşteri)</summary>
    BetterPriceAvailable = 2030,
    /// <summary>Beğenmedim (Müşteri)</summary>
    Disliked = 2042,
    /// <summary>Ürünümün parçası/aksesuarı eksik gönderildi (Müşteri)</summary>
    MissingPartOrAccessory = 2043
}

/// <summary>
/// Trendyol iade kalemi onaylama istek gövdesi (approveClaimLineItems).
/// </summary>
public sealed record TrendyolApproveClaimItemsBody(
    [property: JsonPropertyName("claimLineItemIdList")] IReadOnlyList<string> ClaimLineItemIdList)
{
    /// <summary>Trendyol sözleşmesi boş olsa bile params nesnesini zorunlu tutar.</summary>
    [JsonPropertyName("params")]
    public object Params { get; init; } = new();
}
