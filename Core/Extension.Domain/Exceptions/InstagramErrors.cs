using System.Net;
using Domain.Exceptions;

namespace Extension.Domain.Exceptions;

/// <summary>Instagram doğrudan mesaj hataları. AppException olduğu için standart ApiResponse'a çevrilir.</summary>
public static class InstagramErrors
{
    public static AppException ConversationNotFound => new("INSTAGRAM_001", "Instagram yazışması bulunamadı.", (int)HttpStatusCode.NotFound);

    public static AppException AccountNotLinked => new("INSTAGRAM_002",
        "Instagram hesabı bağlanmamış. Eklenti Ayarları'nda Instagram bağlantısını test edin.", (int)HttpStatusCode.Conflict);

    public static AppException ReplyWindowClosed => new("INSTAGRAM_003",
        "Instagram, kişinin son mesajından 24 saat geçince cevap yazdırmıyor. Kişi yeniden yazınca cevap verebilirsiniz.", (int)HttpStatusCode.Conflict);

    /// <summary>Instagram isteği reddetti; nedeni Instagram'ın mesajıdır.</summary>
    public static AppException RequestFailed(string reason) => new("INSTAGRAM_004", $"Instagram isteği reddetti: {reason}", (int)HttpStatusCode.BadRequest);

    public static AppException AccessTokenMissing => new("INSTAGRAM_005",
        "Instagram erişim anahtarı girilmemiş. Eklenti Ayarları'nda Instagram'ın erişim anahtarını girin.", (int)HttpStatusCode.BadRequest);

    public static AppException LoginNotConfigured => new("INSTAGRAM_006",
        "\"Instagram ile bağlan\" henüz ayarlanmamış. Erişim anahtarını elle girebilir ya da BGZHUB ekibine yazabilirsiniz.", (int)HttpStatusCode.Conflict);

    /// <summary>Bağlantı penceresinden dönen kod tanınmadı: süresi doldu, başka kullanıcıya ait ya da zaten kullanıldı.</summary>
    public static AppException LoginExpired => new("INSTAGRAM_007",
        "Instagram bağlantısının süresi doldu. \"Instagram ile bağlan\" düğmesine yeniden basın.", (int)HttpStatusCode.BadRequest);
}
