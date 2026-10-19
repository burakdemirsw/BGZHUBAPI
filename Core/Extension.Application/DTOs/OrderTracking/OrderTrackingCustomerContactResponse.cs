namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişteki müşterinin **maskelenmemiş** iletişim ve teslimat adresi bilgisi. Müşteriye açık
/// uçlardan döndürülmez; yalnızca belgeye yazmak ve iade gönderisinde paketi verecek tarafı
/// (shipper) kargo firmasına bildirmek için kullanılır. Adres sağlayıcıdaki teslimat adresidir.
/// </summary>
public sealed record OrderTrackingCustomerContactResponse(
    string? FullName,
    string? Address,
    string? Town,
    string? City,
    string? District,
    string? PostalCode,
    string? Phone,
    string? Email);
