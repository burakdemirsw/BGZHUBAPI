using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// DHL Kargo takip durum detayları. DHL'nin kendi alan adları farklıdır (shipmentStatus, statusDateTime ...);
/// DhlCargoService cevabı bu modele çevirir.
/// </summary>
public sealed class DhlShipmentStatus
{
    [JsonPropertyName("shipmentId")]
    public string? ShipmentId { get; set; }

    [JsonPropertyName("statusCode")]
    public string? StatusCode { get; set; }

    [JsonPropertyName("statusName")]
    public string? StatusName { get; set; }

    [JsonPropertyName("statusDate")]
    public string? StatusDate { get; set; }

    [JsonPropertyName("recipientName")]
    public string? RecipientName { get; set; }

    [JsonPropertyName("deliveryDate")]
    public string? DeliveryDate { get; set; }

    /// <summary>DHL'nin teslim bilgisi; bildirmediyse null.</summary>
    [JsonPropertyName("isDelivered")]
    public bool? IsDelivered { get; set; }
}

/// <summary>
/// DHL Kargo paket durum servis cevabı.
/// </summary>
public sealed class DhlPackageStatusResponse
{
    [JsonPropertyName("statuses")]
    public List<DhlShipmentStatus>? Statuses { get; set; }

    [JsonPropertyName("rawJson")]
    public string? RawJson { get; set; }
}

/// <summary>
/// Hepsijet takip sorgusu istek gövdesi (delivery/integration/track).
/// </summary>
public sealed class HepsijetTrackingRequest
{
    [JsonPropertyName("barcodes")]
    public List<string> Barcodes { get; set; } = [];

    [JsonPropertyName("isTrackAdded")]
    public bool IsTrackAdded { get; set; }
}

/// <summary>
/// Hepsijet gönderi hareket (durum geçmişi) satırı.
/// </summary>
public sealed class HepsijetTrackingDetail
{
    [JsonPropertyName("transactionLocation")]
    public string? TransactionLocation { get; set; }

    // Tarih biçimi sağlayıcı tarafında değişebildiği için string tutulur; dönüşüm CargoTrackingCardMapper'da yapılır.
    [JsonPropertyName("transactionDate")]
    public string? TransactionDate { get; set; }

    [JsonPropertyName("integrationStatus")]
    public string? IntegrationStatus { get; set; }
}

/// <summary>
/// Hepsijet barkod bazlı gönderi takip verisi.
/// </summary>
public sealed class HepsijetTrackingItem
{
    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("trackingUrl")]
    public string? TrackingUrl { get; set; }

    [JsonPropertyName("details")]
    public List<HepsijetTrackingDetail>? Details { get; set; }
}

/// <summary>
/// Hepsijet takip servis cevabı.
/// </summary>
public sealed class HepsijetTrackingData
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("data")]
    public List<HepsijetTrackingItem>? Data { get; set; }
}

/// <summary>
/// Sürat Kargo gönderi detay verisi.
/// </summary>
public sealed class SuratShipmentData
{
    [JsonPropertyName("KargoNo")]
    public string? KargoNo { get; set; }

    [JsonPropertyName("Durum")]
    public string? Durum { get; set; }

    [JsonPropertyName("AliciAdi")]
    public string? AliciAdi { get; set; }

    [JsonPropertyName("GondericiAdi")]
    public string? GondericiAdi { get; set; }
}

/// <summary>
/// Sürat Kargo takip servis cevabı.
/// </summary>
public sealed class SuratTrackingResponse
{
    [JsonPropertyName("Gonderiler")]
    public List<SuratShipmentData>? Gonderiler { get; set; }
}

/// <summary>
/// Yurtiçi Kargo gönderi teslimat detay verileri.
/// </summary>
public sealed class YurticiShippingDeliveryDetailVO
{
    [JsonPropertyName("cargoKey")]
    public string? CargoKey { get; set; }

    [JsonPropertyName("errMessage")]
    public string? ErrMessage { get; set; }

    [JsonPropertyName("operationStatus")]
    public string? OperationStatus { get; set; }
}

/// <summary>
/// Yurtiçi Kargo gönderi teslimat ana verisi.
/// </summary>
public sealed class YurticiShippingDeliveryVO
{
    [JsonPropertyName("outFlag")]
    public string? OutFlag { get; set; }

    [JsonPropertyName("outResult")]
    public string? OutResult { get; set; }

    [JsonPropertyName("shippingDeliveryDetailVO")]
    public List<YurticiShippingDeliveryDetailVO>? ShippingDeliveryDetailVO { get; set; }
}

/// <summary>
/// Yurtiçi Kargo takip servis cevabı.
/// </summary>
public sealed class YurticiTrackingResponse
{
    [JsonPropertyName("shippingDeliveryVO")]
    public YurticiShippingDeliveryVO? ShippingDeliveryVO { get; set; }
}

/// <summary>
/// Aras Kargo takip servis cevabı.
/// </summary>
public sealed class ArasTrackingResponse
{
    [JsonPropertyName("source")]
    public string? Source { get; set; }

    [JsonPropertyName("queryType")]
    public int? QueryType { get; set; }

    [JsonPropertyName("trackingNumber")]
    public string? TrackingNumber { get; set; }

    [JsonPropertyName("integrationCode")]
    public string? IntegrationCode { get; set; }

    [JsonPropertyName("xml")]
    public string? Xml { get; set; }

    [JsonPropertyName("schemaXml")]
    public string? SchemaXml { get; set; }

    [JsonPropertyName("diffgramXml")]
    public string? DiffgramXml { get; set; }

    [JsonPropertyName("tableTypeName")]
    public string? TableTypeName { get; set; }

    [JsonPropertyName("xmlNamespace")]
    public string? XmlNamespace { get; set; }
}
