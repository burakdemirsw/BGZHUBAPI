namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişi kargo firmasına bildirmek için sağlayıcıdan okunan bilgiler: siparişin durumu, kapıda
/// ödeme bilgisi ve **maskelenmemiş** alıcı (teslimat adresi + telefon). Personel ekranı ve gönderi
/// isteği içindir; müşteriye açık uçlardan döndürülmez.
/// </summary>
/// <param name="OrderNumber">Sağlayıcıdaki sipariş numarası.</param>
/// <param name="StatusName">Siparişin sağlayıcıdaki durum adı.</param>
/// <param name="IsCancelled">Sipariş iptal edilmiş mi (durum adında "iptal" geçiyor).</param>
/// <param name="IsCashOnDelivery">Siparişin onaylı ödemelerinden biri kapıda ödeme mi.</param>
/// <param name="IsCashPayment">
/// Kapıda ödeme nakit mi (true) kartla mı (false); kapıda ödemesiz siparişte veya iki tip birlikteyse null.
/// </param>
/// <param name="CashOnDeliveryAmount">Kapıda tahsil edilecek tutar; kapıda ödemesiz siparişte 0.</param>
/// <param name="Recipient">Alıcı: teslimat adresindeki ad, adres, il/ilçe, telefon ve üye e-postası.</param>
public sealed record OrderShipmentSourceResponse(
    string OrderNumber,
    string? StatusName,
    bool IsCancelled,
    bool IsCashOnDelivery,
    bool? IsCashPayment,
    decimal CashOnDeliveryAmount,
    OrderTrackingCustomerContactResponse Recipient);
