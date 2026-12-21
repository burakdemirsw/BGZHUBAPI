using System.Net;
using Domain.Exceptions;

namespace Extension.Domain.Exceptions;

/// <summary>WhatsApp mesajlaşma hataları. AppException olduğu için standart ApiResponse'a çevrilir.</summary>
public static class WhatsAppErrors
{
    public static AppException ConversationNotFound => new("WHATSAPP_001", "WhatsApp yazışması bulunamadı.", (int)HttpStatusCode.NotFound);

    public static AppException ReplyWindowClosed => new("WHATSAPP_002",
        "WhatsApp, kişinin son mesajından 24 saat geçince serbest cevap yazdırmıyor. Kişi yeniden yazınca cevap verebilirsiniz.",
        (int)HttpStatusCode.Conflict);

    /// <summary>WhatsApp isteği reddetti; nedeni WhatsApp'ın mesajıdır.</summary>
    public static AppException RequestFailed(string reason) => new("WHATSAPP_003", $"WhatsApp isteği reddetti: {reason}", (int)HttpStatusCode.BadRequest);

    public static AppException AccessTokenMissing => new("WHATSAPP_004",
        "WhatsApp erişim anahtarı girilmemiş. Eklenti Ayarları'nda WhatsApp'ın erişim anahtarını girin.", (int)HttpStatusCode.BadRequest);

    public static AppException PhoneNumberIdMissing => new("WHATSAPP_005",
        "WhatsApp numara kimliği (Phone number ID) girilmemiş. Eklenti Ayarları'nda WhatsApp bilgilerini tamamlayın.", (int)HttpStatusCode.BadRequest);

    public static AppException BusinessAccountIdMissing => new("WHATSAPP_006",
        "WhatsApp Business hesap kimliği (WhatsApp Business Account ID) girilmemiş. Eklenti Ayarları'nda WhatsApp bilgilerini tamamlayın.",
        (int)HttpStatusCode.BadRequest);

    /// <summary>Anahtar başka bir Meta uygulamasına ait: bildirimler o uygulamaya gider, Sohbetler'e mesaj gelmez.</summary>
    public static AppException ForeignApp => new("WHATSAPP_008",
        "Erişim anahtarı BGZHUB uygulamasına ait değil; bu anahtarla mesajlar BGZHUB'a gelmez. Anahtarı Meta Business ayarlarında BGZHUB uygulaması seçilerek oluşturun.",
        (int)HttpStatusCode.BadRequest);

    public static AppException PhoneNumberNotInAccount => new("WHATSAPP_007",
        "Girilen numara kimliği bu WhatsApp Business hesabında yok. İki kimliği WhatsApp Manager'dan yeniden kopyalayın.",
        (int)HttpStatusCode.BadRequest);
}
