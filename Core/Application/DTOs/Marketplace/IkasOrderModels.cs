using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Application.DTOs.Marketplace;

/// <summary>
/// İkas listOrder GraphQL response kök modeli.
/// </summary>
public sealed class IkasOrderResponse
{
    [JsonPropertyName("data")]
    public IkasOrderData? Data { get; set; }
}

public sealed class IkasOrderData
{
    [JsonPropertyName("listOrder")]
    public IkasOrderList? ListOrder { get; set; }
}

public sealed class IkasOrderList
{
    [JsonPropertyName("data")]
    public List<IkasOrder> Data { get; set; } = [];

    [JsonPropertyName("hasNext")]
    public bool HasNext { get; set; }

    [JsonPropertyName("page")]
    public int? Page { get; set; }

    [JsonPropertyName("limit")]
    public int? Limit { get; set; }

    [JsonPropertyName("count")]
    public int? Count { get; set; }
}

public sealed class IkasOrder
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("orderNumber")]
    public string? OrderNumber { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("cancelReason")]
    public string? CancelReason { get; set; }

    [JsonPropertyName("cancelledAt")]
    public long? CancelledAt { get; set; }

    [JsonPropertyName("createdAt")]
    public long CreatedAt { get; set; }

    [JsonPropertyName("orderedAt")]
    public long OrderedAt { get; set; }

    [JsonPropertyName("orderPackageStatus")]
    public string? OrderPackageStatus { get; set; }

    [JsonPropertyName("orderPackages")]
    public List<IkasOrderPackage> OrderPackages { get; set; } = [];

    [JsonPropertyName("customer")]
    public IkasCustomer? Customer { get; set; }

    [JsonPropertyName("orderLineItems")]
    public List<IkasOrderLineItem> OrderLineItems { get; set; } = [];
}

public sealed class IkasCustomer
{
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("firstName")]
    public string? FirstName { get; set; }

    [JsonPropertyName("lastName")]
    public string? LastName { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }
}

public sealed class IkasOrderLineItem
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("price")]
    public decimal Price { get; set; }

    [JsonPropertyName("finalPrice")]
    public decimal FinalPrice { get; set; }

    [JsonPropertyName("status")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public IkasOrderLineItemStatus Status { get; set; }

    [JsonPropertyName("variant")]
    public IkasVariant? Variant { get; set; }
}

public enum IkasOrderLineItemStatus
{
    CANCELLED,
    CANCEL_REJECTED,
    CANCEL_REQUESTED,
    DELIVERED,
    FULFILLED,
    REFUNDED,
    REFUND_REJECTED,
    REFUND_REQUESTED,
    REFUND_REQUEST_ACCEPTED,
    UNFULFILLED
}

public sealed class IkasVariant
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("sku")]
    public string? Sku { get; set; }

    [JsonPropertyName("barcodeList")]
    public List<string> BarcodeList { get; set; } = [];
}

public sealed class IkasOrderPackage
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("orderLineItemIds")]
    public List<string> OrderLineItemIds { get; set; } = [];

    [JsonPropertyName("orderPackageFulfillStatus")]
    public string? OrderPackageFulfillStatus { get; set; }

    [JsonPropertyName("orderPackageNumber")]
    public string? OrderPackageNumber { get; set; }

    [JsonPropertyName("sourceId")]
    public string? SourceId { get; set; }

    [JsonPropertyName("stockLocationId")]
    public string? StockLocationId { get; set; }

    [JsonPropertyName("trackingInfo")]
    public IkasTrackingInfo? TrackingInfo { get; set; }
}

public sealed class IkasTrackingInfo
{
    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("cargoCompany")]
    public string? CargoCompany { get; set; }

    [JsonPropertyName("cargoCompanyId")]
    public string? CargoCompanyId { get; set; }

    [JsonPropertyName("isSendNotification")]
    public bool? IsSendNotification { get; set; }

    [JsonPropertyName("trackingLink")]
    public string? TrackingLink { get; set; }

    [JsonPropertyName("trackingNumber")]
    public string? TrackingNumber { get; set; }

    [JsonPropertyName("shippingLabelImage")]
    public string? ShippingLabelImage { get; set; }
}
