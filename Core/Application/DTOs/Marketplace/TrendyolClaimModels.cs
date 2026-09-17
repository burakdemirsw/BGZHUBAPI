using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Application.DTOs.Marketplace;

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
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("claimId")]
    public string? ClaimId { get; set; }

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

    [JsonPropertyName("customerFirstName")]
    public string? CustomerFirstName { get; set; }

    [JsonPropertyName("customerLastName")]
    public string? CustomerLastName { get; set; }

    // Trendyol bu alanı bazı kayıtlarda sayı, bazılarında metin olarak döner.
    [JsonPropertyName("cargoTrackingNumber")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? CargoTrackingNumber { get; set; }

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

    [JsonPropertyName("items")]
    public List<TrendyolClaimItemGroup> Items { get; set; } = [];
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

    [JsonPropertyName("autoAccepted")]
    public bool? IsAutoAccepted { get; set; }

    [JsonPropertyName("acceptedBySeller")]
    public bool? IsAcceptedBySeller { get; set; }
}

public sealed class TrendyolClaimReason
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("externalReasonId")]
    public long? ExternalReasonId { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }
}

public sealed class TrendyolClaimItemStatus
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}
