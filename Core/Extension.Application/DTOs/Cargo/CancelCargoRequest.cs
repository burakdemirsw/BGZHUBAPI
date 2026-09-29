namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Tüm kargo firmaları için ortak gönderi iptal (silme) isteği.
/// </summary>
public sealed record CancelCargoRequest
{
    /// <summary>Oluşturmada gönderilen entegrasyon kodu (DHL referenceId, Aras IntegrationCode, Yurtiçi cargoKey, Sürat özel takip no, Hepsijet customerDeliveryNo).</summary>
    public string ReferenceId { get; init; } = string.Empty;

    /// <summary>DHL gönderi numarası (barkod oluşturulduysa); diğer firmalarda kullanılmaz.</summary>
    public string? ShipmentId { get; init; }

    /// <summary>Sipariş numarası; yalnızca CargoShipments'ta aramayı kolaylaştırmak için.</summary>
    public string? OrderNumber { get; init; }

    /// <summary>Gönderi oluşturulurken kullanılan ödeme tipi (1 gönderici, 2 alıcı); Yurtiçi/Sürat'ta GO/AO hesabını seçer.</summary>
    public int PaymentType { get; init; } = 1;

    /// <summary>Hepsijet iptal nedeni; boşsa varsayılan metin gönderilir.</summary>
    public string? Reason { get; init; }
}
