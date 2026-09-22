using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti iade / değişim siparişleri response modeli (POST /Order/getcanceledorders).
/// </summary>
public sealed class CicekSepetiClaimResponse
{
    [JsonPropertyName("orderItemList")]
    public List<CicekSepetiClaim> Items { get; set; } = [];
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiClaim
{
    [JsonPropertyName("orderId")]
    public long? OrderId { get; set; }

    [JsonPropertyName("orderItemId")]
    public long? OrderItemId { get; set; }

    [JsonPropertyName("customerName")]
    public string? CustomerName { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("orderItemStatus")]
    public string? OrderItemStatus { get; set; }

    /// <summary>"İade Sebepleri" veya "Değişim Sebepleri".</summary>
    [JsonPropertyName("cancelReason")]
    public string? CancelReason { get; set; }

    [JsonPropertyName("subCancelReason")]
    public string? SubCancelReason { get; set; }

    /// <summary>1 İade, 2 Değişim.</summary>
    [JsonPropertyName("cancelReasonId")]
    public int? CancelReasonId { get; set; }

    [JsonPropertyName("subCancelReasonId")]
    public int? SubCancelReasonId { get; set; }

    /// <summary>Müşteri Haklı, Bayi Haklı, Bayi Onay, Bayi Red, İptal/İknadan Geri Çekildi.</summary>
    [JsonPropertyName("orderItemCancelStatus")]
    public string? OrderItemCancelStatus { get; set; }

    [JsonPropertyName("cargoCompany")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoCompany { get; set; }

    [JsonPropertyName("shipmentTrackingUrl")]
    public string? ShipmentTrackingUrl { get; set; }

    [JsonPropertyName("shipmentNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? ShipmentNumber { get; set; }

    /// <summary>İadenin Çiçeksepeti tarafından belirlenen kargo kodu.</summary>
    [JsonPropertyName("partialNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? PartialNumber { get; set; }

    [JsonPropertyName("variantName")]
    public string? VariantName { get; set; }

    [JsonPropertyName("supplierProductVariantCode")]
    public string? SupplierProductVariantCode { get; set; }

    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("productCode")]
    public string? ProductCode { get; set; }

    [JsonPropertyName("supplierProductCode")]
    public string? SupplierProductCode { get; set; }

    /// <summary>1 İptal siparişi, 2 İade siparişi, 3 Müşteriye geri gönderilecek iade siparişi.</summary>
    [JsonPropertyName("cancelType")]
    public int? CancelType { get; set; }

    [JsonPropertyName("texts")]
    public List<CicekSepetiClaimText> Texts { get; set; } = [];
}

/// <summary>
/// Kişiselleştirilebilir üründe müşterinin girdiği alan (ad + değer).
/// </summary>
public sealed class CicekSepetiClaimText
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("textValue")]
    public string? TextValue { get; set; }
}

/// <summary>
/// İade teslim alındı bildirimi yanıtı; alt sipariş bazında başarı ve doğrulama mesajları döner.
/// </summary>
public sealed class CicekSepetiRefundReceivedResponse
{
    [JsonPropertyName("orderItems")]
    public List<CicekSepetiRefundReceivedItem> OrderItems { get; set; } = [];
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiRefundReceivedItem
{
    [JsonPropertyName("orderItemId")]
    public long? OrderItemId { get; set; }

    [JsonPropertyName("validation")]
    public List<CicekSepetiValidationMessage> Validation { get; set; } = [];

    [JsonPropertyName("isSuccess")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? IsSuccess { get; set; }
}

public sealed class CicekSepetiValidationMessage
{
    [JsonPropertyName("key")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Key { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}
