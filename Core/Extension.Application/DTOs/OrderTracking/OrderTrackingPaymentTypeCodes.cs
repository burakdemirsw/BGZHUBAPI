namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Sipariş takip detayındaki <c>PaymentTypeCode</c> değerleri: sağlayıcının kendi ödeme tipi kodu
/// müşteriye iade yönteminin ne olacağını belirleyen üç sınıfa indirgenir (karta iade, hesaba iade,
/// hediye çeki). Sağlayıcı kodunun kendisi <c>ProviderPaymentTypeCode</c>'dadır.
/// </summary>
public static class OrderTrackingPaymentTypeCodes
{
    /// <summary>Online kart veya kartla çalışan ödeme sağlayıcısı; iade karta yapılır.</summary>
    public const string CreditCard = "CCPayment";

    /// <summary>
    /// Havale/EFT, kapıda ödeme (nakit ya da kart), cari gibi ödemeler; iade müşterinin hesabına
    /// yapılır (IBAN istenir).
    /// </summary>
    public const string Bank = "BankPayment";

    /// <summary>Hediye çeki / puan ile ödeme; iade aynı araçla yapılır.</summary>
    public const string GiftCode = "GiftCodePayment";
}
