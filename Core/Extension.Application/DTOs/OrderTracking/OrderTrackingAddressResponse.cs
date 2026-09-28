namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişin teslimat adresi. Müşteriye açık ekran olduğu için alıcı adı maskeli,
/// telefon son dört hanesiyle döner; açık adres metni taşınmaz.
/// </summary>
public sealed record OrderTrackingAddressResponse(
    string? RecipientName,
    string? MaskedPhone,
    string? City,
    string? District,
    string? Town);
