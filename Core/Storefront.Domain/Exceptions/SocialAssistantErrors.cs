using System.Net;
using Domain.Exceptions;

namespace Storefront.Domain.Exceptions;

/// <summary>Sosyal Medya AI Asistanı'nın hata kataloğu.</summary>
public static class SocialAssistantErrors
{
    public static AppException ChannelNotFound => new("SOCIAL_ASSISTANT_001", "Sosyal medya hesabı bulunamadı ya da şirkette bağlı değil.", (int)HttpStatusCode.NotFound);
    public static AppException ProductSiteInvalid => new("SOCIAL_ASSISTANT_002", "Seçilen site şirkette açık değil ya da ürünleri okunamıyor (Ticimax, ikas ya da Shopify sitesi seçin).", (int)HttpStatusCode.BadRequest);
    public static AppException AssistantModeInvalid => new("SOCIAL_ASSISTANT_003", "Çalışma şekli geçersiz.", (int)HttpStatusCode.BadRequest);
    public static AppException ReplyDelayInvalid(int max) => new("SOCIAL_ASSISTANT_004", $"Bekleme süresi 0 ile {max} saniye arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageFooterTooLong(int max) => new("SOCIAL_ASSISTANT_005", $"Mesaj sonu metni en fazla {max} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException CriticalStockInvalid => new("SOCIAL_ASSISTANT_006", "Kritik stok 0 ya da daha büyük olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CostLimitInvalid => new("SOCIAL_ASSISTANT_007", "Konuşma başına harcama sınırı 0'dan büyük olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException SiteDomainInvalid => new("SOCIAL_ASSISTANT_008", "Site adresi geçersiz (örn. magazam.com).", (int)HttpStatusCode.BadRequest);
    public static AppException RatingStyleInvalid => new("SOCIAL_ASSISTANT_009", "Puan biçimi geçersiz.", (int)HttpStatusCode.BadRequest);
    public static AppException PrivacyNoticeUrlInvalid => new("SOCIAL_ASSISTANT_010", "Aydınlatma metninin adresi geçersiz (https:// ile başlayan tam adres yazın).", (int)HttpStatusCode.BadRequest);
    public static AppException PrivacyNoticeRequired => new("SOCIAL_ASSISTANT_011", "Onay istenecekse aydınlatma metninin adresini yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException BlockedUsernameInvalid => new("SOCIAL_ASSISTANT_012", "Kullanıcı adı geçersiz (örn. @magazam).", (int)HttpStatusCode.BadRequest);
    public static AppException BlockedNoteTooLong(int max) => new("SOCIAL_ASSISTANT_013", $"Not en fazla {max} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException BlockedLimitReached(int max) => new("SOCIAL_ASSISTANT_014", $"En fazla {max} hesap engellenebilir.", (int)HttpStatusCode.BadRequest);
}
