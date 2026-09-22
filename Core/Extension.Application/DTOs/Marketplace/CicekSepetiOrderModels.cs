using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti sipariş listesi response modeli (POST /Order/GetOrders).
/// </summary>
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiOrderResponse
{
    [JsonPropertyName("orderListCount")]
    public int? OrderListCount { get; set; }

    /// <summary>Her kayıt bir alt siparişi (orderItemId) temsil eder; aynı orderId birden fazla satırda geçebilir.</summary>
    [JsonPropertyName("supplierOrderListWithBranch")]
    public List<CicekSepetiOrder> Orders { get; set; } = [];
}

/// <summary>
/// Çiçeksepeti alt sipariş satırı. Doküman ile örnek yanıtın tip uyuşmadığı alanlar (kargo firması, teslimat tipi,
/// parça numarası) metin olarak okunur.
/// </summary>
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiOrder
{
    [JsonPropertyName("branchId")]
    public long? BranchId { get; set; }

    [JsonPropertyName("customerId")]
    public long? CustomerId { get; set; }

    [JsonPropertyName("accountCode")]
    public string? AccountCode { get; set; }

    [JsonPropertyName("accountCodePrefix")]
    public string? AccountCodePrefix { get; set; }

    /// <summary>Ana sipariş numarası.</summary>
    [JsonPropertyName("orderId")]
    public long? OrderId { get; set; }

    /// <summary>Alt sipariş numarası; fatura ve iade işlemleri bu numarayla yapılır.</summary>
    [JsonPropertyName("orderItemId")]
    public long? OrderItemId { get; set; }

    /// <summary>dd/MM/yyyy.</summary>
    [JsonPropertyName("orderCreateDate")]
    public string? OrderCreateDate { get; set; }

    /// <summary>HH:mm.</summary>
    [JsonPropertyName("orderCreateTime")]
    public string? OrderCreateTime { get; set; }

    [JsonPropertyName("orderModifyDate")]
    public string? OrderModifyDate { get; set; }

    [JsonPropertyName("orderModifyTime")]
    public string? OrderModifyTime { get; set; }

    [JsonPropertyName("cargoPrice")]
    public decimal? CargoPrice { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("cardMessage")]
    public string? CardMessage { get; set; }

    /// <summary>Kart için girilen video mesajının linki (QR koda çevrilip karta basılabilir).</summary>
    [JsonPropertyName("qrCodeMessage")]
    public string? QrCodeMessage { get; set; }

    /// <summary>Aynı gün servis (kurye) gönderim ücreti.</summary>
    [JsonPropertyName("deliveryCharge")]
    public decimal? DeliveryCharge { get; set; }

    [JsonPropertyName("orderPaymentType")]
    public string? OrderPaymentType { get; set; }

    [JsonPropertyName("orderItemStatusId")]
    public int? OrderItemStatusId { get; set; }

    [JsonPropertyName("orderProductStatus")]
    public string? OrderProductStatus { get; set; }

    [JsonPropertyName("orderItemTextListModel")]
    public List<CicekSepetiOrderItemText> OrderItemTexts { get; set; } = [];

    [JsonPropertyName("discount")]
    public decimal? Discount { get; set; }

    [JsonPropertyName("totalPrice")]
    public decimal? TotalPrice { get; set; }

    [JsonPropertyName("tax")]
    public decimal? Tax { get; set; }

    [JsonPropertyName("receiverName")]
    public string? ReceiverName { get; set; }

    /// <summary>Yalnızca tedarikçi kendi kargo anlaşmasını kullanıyorsa dolu gelir.</summary>
    [JsonPropertyName("receiverPhone")]
    public string? ReceiverPhone { get; set; }

    [JsonPropertyName("receiverAddress")]
    public string? ReceiverAddress { get; set; }

    [JsonPropertyName("deliveryType")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? DeliveryType { get; set; }

    [JsonPropertyName("deliveryDate")]
    public string? DeliveryDate { get; set; }

    [JsonPropertyName("requestedDeliveryDate")]
    public string? RequestedDeliveryDate { get; set; }

    [JsonPropertyName("cargoCompany")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoCompany { get; set; }

    [JsonPropertyName("receiverCity")]
    public string? ReceiverCity { get; set; }

    [JsonPropertyName("receiverRegion")]
    public string? ReceiverRegion { get; set; }

    [JsonPropertyName("receiverDistrict")]
    public string? ReceiverDistrict { get; set; }

    [JsonPropertyName("senderName")]
    public string? SenderName { get; set; }

    /// <summary>Şirket faturası kesilecekse fatura adresi; müşteri girmediyse boş gelebilir.</summary>
    [JsonPropertyName("senderAddress")]
    public string? SenderAddress { get; set; }

    [JsonPropertyName("senderTaxNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? SenderTaxNumber { get; set; }

    [JsonPropertyName("senderTaxOfficeName")]
    public string? SenderTaxOfficeName { get; set; }

    [JsonPropertyName("senderCity")]
    public string? SenderCity { get; set; }

    [JsonPropertyName("senderRegion")]
    public string? SenderRegion { get; set; }

    /// <summary>Doluysa şirket faturası kesilir.</summary>
    [JsonPropertyName("senderCompanyName")]
    public string? SenderCompanyName { get; set; }

    [JsonPropertyName("cargoNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? CargoNumber { get; set; }

    [JsonPropertyName("shipmentTrackingUrl")]
    public string? ShipmentTrackingUrl { get; set; }

    [JsonPropertyName("productId")]
    public long? ProductId { get; set; }

    /// <summary>Ürünün Çiçeksepeti kodu.</summary>
    [JsonPropertyName("productCode")]
    public string? ProductCode { get; set; }

    /// <summary>Tedarikçi ürün kodu; varyantlı üründe tedarikçi varyant kodu.</summary>
    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("quantity")]
    public decimal? Quantity { get; set; }

    [JsonPropertyName("quantityUnit")]
    public string? QuantityUnit { get; set; }

    [JsonPropertyName("invoiceEmail")]
    public string? InvoiceEmail { get; set; }

    [JsonPropertyName("isOrderStatusActive")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? IsOrderStatusActive { get; set; }

    /// <summary>Çiçeksepeti kargo entegrasyonunda kargo firmasına giden tekil kod (ör. 123456789-10).</summary>
    [JsonPropertyName("partialNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? PartialNumber { get; set; }

    /// <summary>Sipariş anındaki tedarikçi hakediş oranı.</summary>
    [JsonPropertyName("allowanceRate")]
    public decimal? AllowanceRate { get; set; }

    /// <summary>Vade farkı.</summary>
    [JsonPropertyName("credit")]
    public decimal? Credit { get; set; }

    /// <summary>İade/değişimde 1 müşteri haklı (para iadesi), 2 tedarikçi haklı (sipariş tekrar gönderilir).</summary>
    [JsonPropertyName("cancellationResult")]
    public int? CancellationResult { get; set; }

    [JsonPropertyName("branchDiscountPart")]
    public decimal? BranchDiscountPart { get; set; }

    [JsonPropertyName("csDiscountPart")]
    public decimal? CsDiscountPart { get; set; }

    [JsonPropertyName("invoicePrice")]
    public decimal? InvoicePrice { get; set; }

    [JsonPropertyName("isInvoiceSent")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? IsInvoiceSent { get; set; }

    [JsonPropertyName("itemPrice")]
    public decimal? ItemPrice { get; set; }

    /// <summary>1 Çiçeksepeti kargo entegrasyonu, 2 tedarikçinin kendi kargo entegrasyonu.</summary>
    [JsonPropertyName("cargoModelType")]
    public int? CargoModelType { get; set; }

    [JsonPropertyName("orderItemStatusHistoryList")]
    public List<CicekSepetiOrderStatusHistory> StatusHistory { get; set; } = [];
}

/// <summary>
/// Kişiselleştirme bilgisi. Çiçeksepeti'nde <c>value</c> alan adını, <c>text</c> müşterinin girdiği değeri taşır.
/// </summary>
public sealed class CicekSepetiOrderItemText
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("value")]
    public string? Value { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiOrderStatusHistory
{
    [JsonPropertyName("orderItemId")]
    public long? OrderItemId { get; set; }

    [JsonPropertyName("partialNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? PartialNumber { get; set; }

    [JsonPropertyName("orderItemStatusId")]
    public int? OrderItemStatusId { get; set; }

    [JsonPropertyName("transactionTime")]
    public string? TransactionTime { get; set; }

    [JsonPropertyName("shipmentTrackingUrl")]
    public string? ShipmentTrackingUrl { get; set; }

    [JsonPropertyName("shipmentNumber")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? ShipmentNumber { get; set; }

    [JsonPropertyName("createdOn")]
    public string? CreatedOn { get; set; }
}
