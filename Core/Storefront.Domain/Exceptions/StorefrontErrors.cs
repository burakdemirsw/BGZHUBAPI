using System.Net;
using Domain.Exceptions;

namespace Storefront.Domain.Exceptions;

/// <summary>
/// Site chatbotu (Storefront) hata kataloğu. Ana sistemin AppErrors'ı değiştirilmez; aynı <see cref="AppException"/>
/// tipini kullandığı için ExceptionHandlingMiddleware bunları da standart ApiResponse'a çevirir.
/// </summary>
public static class StorefrontErrors
{
    // ── Panel (widget ayarı) ──
    public static AppException CompanyNotResolved => new("STOREFRONT_001", "Kullanıcının şirketi bulunamadı.", (int)HttpStatusCode.Forbidden);
    public static AppException WidgetNotFound => new("STOREFRONT_002", "Bu şirket için site chatbotu henüz kurulmadı.", (int)HttpStatusCode.NotFound);
    public static AppException SourceExtensionInvalid => new("STOREFRONT_003", "Seçilen e-ticaret eklentisi şirkette açık değil ya da desteklenmiyor (şimdilik yalnız Ticimax).", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetTitleRequired => new("STOREFRONT_004", "Sohbet başlığı boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetPositionInvalid => new("STOREFRONT_005", "Konum yalnız 'right' (sağ alt) ya da 'left' (sol alt) olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetColorInvalid => new("STOREFRONT_006", "Renk #RRGGBB biçiminde olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetDomainInvalid(string domain) => new("STOREFRONT_007", $"Geçersiz alan adı: {domain}", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetDomainRequired => new("STOREFRONT_008", "Sohbetin çalışacağı en az bir alan adı girilmelidir.", (int)HttpStatusCode.BadRequest);

    // ── Müşteriye açık uçlar ──
    // Anahtar yanlış, widget pasif ya da istek izinli olmayan bir siteden geliyorsa aynı cevap döner:
    // hangi anahtarın var olduğu dışarıya sızmaz.
    public static AppException WidgetUnavailable => new("STOREFRONT_101", "Sohbet şu anda kullanılamıyor.", (int)HttpStatusCode.NotFound);
    public static AppException SessionNotFound => new("STOREFRONT_102", "Sohbet oturumu bulunamadı ya da süresi doldu; sayfayı yenileyin.", (int)HttpStatusCode.Unauthorized);
    public static AppException MessageRequired => new("STOREFRONT_103", "Mesaj boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageTooLong(int maxLength) => new("STOREFRONT_104", $"Mesaj en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException SessionMessageLimitReached => new("STOREFRONT_105", "Bu sohbette mesaj sınırına ulaşıldı; yeni bir sohbet başlatın.", (int)HttpStatusCode.TooManyRequests);

    // ── Mağaza bilgileri / ürün dizini (panel) ──
    public static AppException KnowledgeNotFound => new("STOREFRONT_009", "Mağaza bilgisi bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException KnowledgeTitleRequired => new("STOREFRONT_010", "Başlık boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeContentRequired => new("STOREFRONT_011", "İçerik boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException CatalogProviderNotSupported(string code) => new("STOREFRONT_012", $"Bu e-ticaret eklentisinden ürün okunamıyor: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeTooLong(string field, int maxLength) => new("STOREFRONT_013", $"{field} en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetAiModelInvalid => new("STOREFRONT_014", "Seçilen AI sağlayıcısı ya da modeli aktif değil.", (int)HttpStatusCode.BadRequest);

    // ── Ödeme yöntemi eşlemesi (panel) ──
    public static AppException PaymentMethodRequired => new("STOREFRONT_015", "En az bir ödeme yöntemi açık olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentMethodUnknown(string code) => new("STOREFRONT_016", $"Bilinmeyen ödeme yöntemi: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentCodeInvalid(string name) => new("STOREFRONT_017", $"{name}: kodlar 0'dan büyük tam sayı olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentTypeRequired(string name) => new("STOREFRONT_018", $"{name}: e-ticaret sitesindeki ödeme tipi kodu girilmelidir.", (int)HttpStatusCode.BadRequest);

    // ── Sepet (sohbet içi) ──
    public static AppException ActionInvalid(string action) => new("STOREFRONT_106", $"Bilinmeyen işlem: {action}", (int)HttpStatusCode.BadRequest);
    public static AppException ProductNotFound => new("STOREFRONT_107", "Ürün bulunamadı ya da satışta değil.", (int)HttpStatusCode.NotFound);
    public static AppException VariantRequired => new("STOREFRONT_108", "Lütfen önce beden / renk seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException VariantOutOfStock => new("STOREFRONT_109", "Seçilen ürün şu anda stokta yok.", (int)HttpStatusCode.Conflict);
    public static AppException QuantityExceedsStock(int available) => new("STOREFRONT_110", $"Bu üründen en fazla {available} adet eklenebilir.", (int)HttpStatusCode.Conflict);
    public static AppException QuantityInvalid => new("STOREFRONT_111", "Adet 1 ile 99 arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CartLineNotFound => new("STOREFRONT_112", "Sepette bu ürün bulunamadı.", (int)HttpStatusCode.NotFound);

    // ── Sipariş tamamlama (sohbet içi) ──
    public static AppException CartEmpty => new("STOREFRONT_113", "Sepetiniz boş; önce ürün ekleyin.", (int)HttpStatusCode.BadRequest);
    public static AppException FieldRequired(string field) => new("STOREFRONT_114", $"{field} boş olamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException FieldTooLong(string field, int maxLength) => new("STOREFRONT_115", $"{field} en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException PhoneInvalid => new("STOREFRONT_116", "Cep telefonunu 05XX XXX XX XX biçiminde yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException EmailInvalid => new("STOREFRONT_117", "E-posta adresi geçerli değil.", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentMethodInvalid => new("STOREFRONT_118", "Seçilen ödeme yöntemi kullanılamıyor.", (int)HttpStatusCode.BadRequest);
    public static AppException CheckoutCustomerRequired => new("STOREFRONT_119", "Önce ad, soyad ve iletişim bilgilerinizi girin.", (int)HttpStatusCode.BadRequest);
    public static AppException PhoneVerificationRequired => new("STOREFRONT_120", "Önce telefonunuza gönderilen kodu girin.", (int)HttpStatusCode.BadRequest);
    public static AppException VerificationCodeInvalid => new("STOREFRONT_121", "Kod hatalı; tekrar deneyin.", (int)HttpStatusCode.BadRequest);
    public static AppException VerificationCodeExpired => new("STOREFRONT_122", "Kodun süresi doldu; yeni kod isteyin.", (int)HttpStatusCode.BadRequest);
    public static AppException VerificationAttemptsExceeded => new("STOREFRONT_123", "Çok fazla hatalı deneme yapıldı; yeni kod isteyin.", (int)HttpStatusCode.TooManyRequests);
    public static AppException VerificationSendLimitReached => new("STOREFRONT_124", "Bu sohbette en fazla 3 kod gönderilebilir.", (int)HttpStatusCode.TooManyRequests);
    public static AppException VerificationSendFailed => new("STOREFRONT_125", "Doğrulama kodu gönderilemedi; biraz sonra tekrar deneyin.", (int)HttpStatusCode.BadGateway);
    public static AppException CheckoutAddressRequired => new("STOREFRONT_126", "Önce teslimat adresinizi girin.", (int)HttpStatusCode.BadRequest);
    public static AppException CheckoutPaymentRequired => new("STOREFRONT_127", "Önce ödeme yöntemini seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderGatewayNotSupported(string code) => new("STOREFRONT_128", $"Bu e-ticaret eklentisine sipariş gönderilemiyor: {code}", (int)HttpStatusCode.BadRequest);
}
