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
}
