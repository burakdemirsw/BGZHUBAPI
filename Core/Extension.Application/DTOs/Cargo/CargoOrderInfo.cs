namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Kargo oluşturma isteğindeki gönderi (sipariş) bilgileri.
/// </summary>
public sealed record CargoOrderInfo
{
    /// <summary>Sipariş / irsaliye numarası (MNG billOfLandingId, Aras TradingWaybillNumber, Yurtiçi waybillNo).</summary>
    public string OrderNumber { get; init; } = string.Empty;

    /// <summary>Firmaya giden tekil entegrasyon kodu (MNG referenceId, Aras IntegrationCode, Yurtiçi cargoKey, Sürat ReferansNo, Hepsijet customerDeliveryNo).</summary>
    public string ReferenceId { get; init; } = string.Empty;

    /// <summary>Gönderi barkodu; boşsa ReferenceId kullanılır (MNG).</summary>
    public string? Barcode { get; init; }

    /// <summary>1: Gönderici öder, 2: Alıcı öder. Yurtiçi/Sürat'ta hangi hesabın (GO/AO) kullanılacağını da belirler.</summary>
    public int PaymentType { get; init; } = 1;

    /// <summary>1: Dosya, 2: Mi, 3: Paket, 4: Koli.</summary>
    public int PackagingType { get; init; } = 3;

    public bool IsCashOnDelivery { get; init; }

    /// <summary>Kapıda ödeme tutarı (TL); yalnızca IsCashOnDelivery ise kullanılır.</summary>
    public decimal CodAmount { get; init; }

    /// <summary>Kapıda ödeme nakit mi? true: nakit, false: kredi kartı, null: firmanın varsayılanı.</summary>
    public bool? IsCashPayment { get; init; }

    /// <summary>MNG: 1 Standart, 7 Gün içi, 8 Akşam teslimat.</summary>
    public int ShipmentServiceType { get; init; } = 1;

    /// <summary>MNG: 1 Adrese teslim, 2 Alıcısı haberli.</summary>
    public int DeliveryType { get; init; } = 1;

    public string? Content { get; init; }
    public string? Description { get; init; }

    public int SmsPreference1 { get; init; }
    public int SmsPreference2 { get; init; }
    public int SmsPreference3 { get; init; }

    public string? MarketPlaceShortCode { get; init; }
    public string? MarketPlaceSaleCode { get; init; }
}
