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
    public static AppException SourceExtensionInvalid => new("STOREFRONT_003", "Seçilen e-ticaret eklentisi şirkette açık değil ya da desteklenmiyor (Ticimax ya da ikas sitesi seçin).", (int)HttpStatusCode.BadRequest);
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
    /// <summary>
    /// Oturumda telefon yok ve istenen işlem telefon gerektiriyor ("sohbetten önce telefon" açık ya da yetkiliye bildiriliyor);
    /// widget bu kodla telefon formunu gösterir.
    /// </summary>
    public static AppException PhoneRequiredBeforeChat => new("STOREFRONT_129", "Devam etmek için ad soyad ve cep telefonunuzu girin.", (int)HttpStatusCode.BadRequest);
    public static AppException VisitorNameInvalid => new("STOREFRONT_139", "Adınızı ve soyadınızı birlikte yazın.", (int)HttpStatusCode.BadRequest);

    // ── Sohbeti puanlama ──
    public static AppException RatingScoreInvalid(int min, int max) => new("STOREFRONT_140", $"Puan {min} ile {max} arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException RatingNotAvailable => new("STOREFRONT_141", "Puan vermek için önce sohbete bir mesaj yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException FeedbackMessageNotFound => new("STOREFRONT_142", "Bu cevap artık değerlendirilemiyor.", (int)HttpStatusCode.NotFound);

    // ── Engelleme (sohbet içi); widget bu kodla yazma alanını kapatır ──
    public static AppException VisitorNotAllowed => new("STOREFRONT_143", "Bu sohbete mesaj yazamazsınız.", (int)HttpStatusCode.Forbidden);

    // ── Sesli mesaj ve tepki (sohbet içi; sesli mesaj hataları panelde de kullanılır) ──
    public static AppException VoiceUnavailable => new("STOREFRONT_145", "Sesli mesaj şu anda kullanılamıyor; lütfen yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException VoiceInvalid => new("STOREFRONT_146", "Ses kaydı okunamadı; yeniden kaydedin.", (int)HttpStatusCode.BadRequest);
    public static AppException VoiceTooLarge(int maxSeconds) => new("STOREFRONT_147", $"Ses kaydı çok uzun; en fazla {maxSeconds} saniye kaydedin.", (int)HttpStatusCode.BadRequest);
    public static AppException VoiceLimitReached => new("STOREFRONT_148", "Bu sohbette gönderilebilecek sesli mesaj sayısına ulaşıldı.", (int)HttpStatusCode.TooManyRequests);
    public static AppException VoiceStoreFailed => new("STOREFRONT_149", "Ses kaydı saklanamadı; biraz sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
    public static AppException ReactionMessageNotFound => new("STOREFRONT_150", "Bu mesaja tepki verilemiyor.", (int)HttpStatusCode.NotFound);

    // ── Fotoğraf (sohbet içi) ──
    public static AppException PhotoUnavailable => new("STOREFRONT_134", "Fotoğraf gönderimi şu anda kullanılamıyor.", (int)HttpStatusCode.BadRequest);
    public static AppException PhotoInvalid => new("STOREFRONT_135", "Fotoğraf okunamadı; JPEG, PNG ya da WebP bir görsel gönderin.", (int)HttpStatusCode.BadRequest);
    public static AppException PhotoTooLarge(int maxMegabytes) => new("STOREFRONT_136", $"Fotoğraf en fazla {maxMegabytes} MB olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException PhotoLimitReached => new("STOREFRONT_137", "Bu sohbette gönderilebilecek fotoğraf sayısına ulaşıldı.", (int)HttpStatusCode.TooManyRequests);

    // ── PDF (sohbet içi) ──
    public static AppException DocumentInvalid => new("STOREFRONT_266", "PDF açılamadı; dosyayı yeniden indirip tekrar gönderin.", (int)HttpStatusCode.BadRequest);
    public static AppException DocumentTooLarge(int maxMegabytes) => new("STOREFRONT_267", $"PDF en fazla {maxMegabytes} MB olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException DocumentLimitReached => new("STOREFRONT_268", "Bu sohbette gönderilebilecek PDF sayısına ulaşıldı.", (int)HttpStatusCode.TooManyRequests);

    // ── Ürün dizini (panel); STOREFRONT_009-011 ve 013 eski mağaza bilgileri ekranınındı (artık ortak Bilgi Bankası) ──
    public static AppException CatalogProviderNotSupported(string code) => new("STOREFRONT_012", $"Bu e-ticaret eklentisinden ürün okunamıyor: {code}", (int)HttpStatusCode.BadRequest);
    // STOREFRONT_014 widget'ın AI modeli içindi; model artık uygulamanın AI Ayarları'nda (AI_026-028).

    // ── Ödeme yöntemi eşlemesi (panel) ──
    public static AppException PaymentMethodRequired => new("STOREFRONT_015", "En az bir ödeme yöntemi açık olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentMethodUnknown(string code) => new("STOREFRONT_016", $"Bilinmeyen ödeme yöntemi: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentCodeInvalid(string name) => new("STOREFRONT_017", $"{name}: kodlar 0'dan büyük tam sayı olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentFeeInvalid(string name, string reason) => new("STOREFRONT_167", $"{name}: {reason}", (int)HttpStatusCode.BadRequest);
    public static AppException PaymentTypeRequired(string name) => new("STOREFRONT_018", $"{name}: e-ticaret sitesindeki ödeme tipi kodu girilmelidir.", (int)HttpStatusCode.BadRequest);

    // ── Sohbetler (panel) ──
    public static AppException ConversationNotFound => new("STOREFRONT_019", "Sohbet bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException ConversationExpired => new("STOREFRONT_020", "Bu sohbetin süresi doldu; ziyaretçi yeni mesajı göremez.", (int)HttpStatusCode.BadRequest);
    public static AppException OperatorMessageTooLong(int maxLength) => new("STOREFRONT_021", $"Mesaj en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ConversationMessageNotFound => new("STOREFRONT_025", "Mesaj bulunamadı; daha önce silinmiş olabilir.", (int)HttpStatusCode.NotFound);
    public static AppException AssigneeInvalid => new("STOREFRONT_041", "Sohbet yalnız şirketinizdeki aktif bir kullanıcıya atanabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeSuggestionSelectionInvalid(int max) => new("STOREFRONT_042", $"Analiz için en az 1, en fazla {max} sohbet seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeSuggestionNothingToAnalyze => new("STOREFRONT_043", "Seçilen sohbetlerde incelenecek yazışma yok.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeSuggestionModelMissing => new("STOREFRONT_044", "AI modeli tanımlı değil; Ayarlar ekranının Yapay Zekâ bölümünden model seçilmeli.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeSuggestionFailed => new("STOREFRONT_045", "Sohbetler analiz edilemedi; biraz sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
    public static AppException KnowledgeSiteAddressInvalid => new("STOREFRONT_082", "Sitenizin adresini www.magazaniz.com biçiminde yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeSiteUnreachable(string host) => new("STOREFRONT_083", $"{host} açılamadı; adresi kontrol edip yeniden deneyin.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeSiteEmpty => new("STOREFRONT_084", "Sitede okunabilen bilgi bulunamadı. İade ya da kargo gibi bir bilgi sayfanızın adresini yazıp yeniden deneyin.", (int)HttpStatusCode.BadRequest);
    public static AppException KnowledgeSiteAnalysisFailed => new("STOREFRONT_085", "Sitedeki bilgiler hazırlanamadı; biraz sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);

    public static AppException VisitorBlocked => new("STOREFRONT_047", "Bu kişi engellendi; mesaj yazmak için önce engeli kaldırın.", (int)HttpStatusCode.BadRequest);
    public static AppException AttachmentRequired => new("STOREFRONT_048", "Gönderilecek dosyayı seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException AttachmentTypeInvalid(string allowed) => new("STOREFRONT_049", $"Bu dosya gönderilemiyor. Gönderilebilen türler: {allowed}.", (int)HttpStatusCode.BadRequest);
    public static AppException AttachmentTooLarge(int maxMegabytes) => new("STOREFRONT_050", $"Dosya en fazla {maxMegabytes} MB olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException AttachmentStoreFailed => new("STOREFRONT_051", "Dosya kaydedilemedi; biraz sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
    public static AppException ReplyMessageNotFound => new("STOREFRONT_052", "Alıntılanan mesaj bulunamadı; silinmiş olabilir.", (int)HttpStatusCode.BadRequest);

    // ── Etiketler ve hızlı yanıtlar (Sohbetler) ──
    public static AppException ChatLabelNameInvalid(int maxLength) => new("STOREFRONT_053", $"Etiket adı boş olamaz ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ChatLabelExists(string name) => new("STOREFRONT_054", $"\"{name}\" adında bir etiket zaten var.", (int)HttpStatusCode.Conflict);
    public static AppException ChatLabelNotFound => new("STOREFRONT_055", "Etiket bulunamadı; silinmiş olabilir.", (int)HttpStatusCode.NotFound);
    public static AppException ChatLabelLimitReached(int max) => new("STOREFRONT_056", $"En fazla {max} etiket eklenebilir.", (int)HttpStatusCode.BadRequest);

    // ── Engelli numaralar (panel) ──
    public static AppException BlockedPhoneExists(string phone) => new("STOREFRONT_077", $"{phone} zaten engelli numaralar listesinde.", (int)HttpStatusCode.Conflict);
    public static AppException BlockedPhoneNotFound => new("STOREFRONT_078", "Numara listede bulunamadı; engeli kaldırılmış olabilir.", (int)HttpStatusCode.NotFound);

    // ── Mesaj işlemleri, ürün kartı, sesli mesaj ve toplu işlem (Sohbetler) ──
    public static AppException ReactionInvalid => new("STOREFRONT_060", "Bu emoji tepki olarak kullanılamıyor.", (int)HttpStatusCode.BadRequest);
    public static AppException ReactionNotAllowed => new("STOREFRONT_061", "Yalnız ziyaretçinin mesajına tepki verilebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageNotEditable => new("STOREFRONT_062", "Yalnız kendi yazdığınız metin mesajını düzenleyebilirsiniz.", (int)HttpStatusCode.BadRequest);
    public static AppException ForwardTargetInvalid(int max) => new("STOREFRONT_063", $"Mesajı iletmek için en az 1, en fazla {max} sohbet seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageNotForwardable => new("STOREFRONT_064", "Bu mesaj iletilemez; yalnız yazı, fotoğraf, dosya, ses, ürün ve bağlantı iletilebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ProductCardUnavailable => new("STOREFRONT_065", "Ürün sitede satışta değil ya da fiyatı okunamadı; başka bir ürün seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException BulkSelectionInvalid(int max) => new("STOREFRONT_066", $"Toplu işlem için en az 1, en fazla {max} sohbet seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException BulkActionInvalid => new("STOREFRONT_067", "Bu toplu işlem bilinmiyor.", (int)HttpStatusCode.BadRequest);

    // ── Sipariş kaynağı ──
    public static AppException OrderSourceInvalid(int maxLength) => new("STOREFRONT_081", $"Sipariş kaynağı en fazla {maxLength} karakterlik tek satır bir ad olmalıdır.", (int)HttpStatusCode.BadRequest);

    // ── Müşteriler (panel) ──
    public static AppException CustomerNotFound => new("STOREFRONT_022", "Müşteri bulunamadı.", (int)HttpStatusCode.NotFound);

    // ── Siparişler ve taslak siparişler (panel) ──
    public static AppException OrderNotFound => new("STOREFRONT_023", "Sipariş bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException DraftOrderNotFound => new("STOREFRONT_024", "Taslak sipariş bulunamadı; siparişe dönüşmüş ya da sepeti boşaltılmış olabilir.", (int)HttpStatusCode.NotFound);
    public static AppException SiteCartRangeInvalid(int maxDays) => new("STOREFRONT_208", $"Başlangıç tarihi bitişten sonra olamaz; sitedeki sepetler en fazla {maxDays} günlük aralıkla okunur.", (int)HttpStatusCode.BadRequest);
    public static AppException SiteCartsUnreachable(string site) => new("STOREFRONT_209", $"{site} sitenizden sepetler şu anda okunamadı; biraz sonra tekrar deneyin.", (int)HttpStatusCode.ServiceUnavailable);

    // ── Mesai saatleri (panel) ──
    public static AppException WorkingHoursRequired => new("STOREFRONT_026", "Mesai saatlerini bildirmek için en az bir açık gün seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException WorkingHoursInvalid => new("STOREFRONT_027", "Mesai saatleri geçersiz: her gün bir kez girilmeli, saatler SS:dd biçiminde ve bitiş başlangıçtan sonra olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException OutOfHoursMessageTooLong(int maxLength) => new("STOREFRONT_028", $"Mesai dışı mesajı en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException VisibilityHoursRequired => new("STOREFRONT_029", "Sohbetin görüneceği saatler için en az bir gün ve saatini girin.", (int)HttpStatusCode.BadRequest);
    public static AppException VisibilityModeInvalid => new("STOREFRONT_031", "Sohbetin görüneceği zaman yalnız 'always', 'within' ya da 'outside' olabilir.", (int)HttpStatusCode.BadRequest);

    // ── Yönlendirmeler (panel) ──
    public static AppException ShortcutLimitExceeded(int max) => new("STOREFRONT_032", $"En fazla {max} yönlendirme eklenebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ShortcutLauncherLimitExceeded(int max) => new("STOREFRONT_033", $"Sohbet düğmesinde en fazla {max} yönlendirme gösterilebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ShortcutHeaderLimitExceeded(int max) => new("STOREFRONT_250", $"Sohbetin başlığında en fazla {max} yönlendirme gösterilebilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ShortcutTypeInvalid => new("STOREFRONT_034", "Yönlendirmenin türü yalnız 'order_tracking', 'link' ya da 'message' olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ShortcutLabelInvalid(int maxLength) => new("STOREFRONT_035", $"Yönlendirme düğmesinin yazısı boş olamaz ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ShortcutUrlInvalid(string label) => new("STOREFRONT_036", $"\"{label}\" yönlendirmesinin adresi geçersiz; https:// ile başlayan bir adres girin.", (int)HttpStatusCode.BadRequest);
    public static AppException ShortcutMessageInvalid(string label, int maxLength) => new("STOREFRONT_037", $"\"{label}\" yönlendirmesinin sorusu boş olamaz ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ShortcutOrderTrackingRepeated => new("STOREFRONT_038", "Sipariş takip yönlendirmesi bir kez eklenebilir.", (int)HttpStatusCode.BadRequest);

    // ── Sohbet başına harcama sınırı (panel) ──
    public static AppException MaxAiCostPerChatInvalid(decimal max) => new("STOREFRONT_030", $"Sohbet başına en fazla harcama 0,01 ile {max:0} TL arasında olmalıdır; sınır istemiyorsanız boş bırakın.", (int)HttpStatusCode.BadRequest);

    // ── Tema (panel) ──
    public static AppException WidgetThemeInvalid => new("STOREFRONT_040", "Seçilen sohbet teması geçersiz.", (int)HttpStatusCode.BadRequest);

    // ── Tasarım Ayarları: temaların tanımı (Sistem Yöneticisi) ──
    public static AppException WidgetThemeNotFound => new("STOREFRONT_285", "Tema bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException WidgetThemeCodeInvalid => new("STOREFRONT_286", "Tema kodu küçük harfle başlamalı; yalnız küçük harf, rakam ve tire içerebilir (2-20 karakter, örn. butik-gece).", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeCodeTaken => new("STOREFRONT_287", "Bu kodla bir tema zaten var.", (int)HttpStatusCode.Conflict);
    public static AppException WidgetThemeNameInvalid(int max) => new("STOREFRONT_288", $"Tema adı boş olamaz ve en fazla {max} karakter olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeDescriptionTooLong(int max) => new("STOREFRONT_289", $"Açıklama en fazla {max} karakter olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeColorInvalid => new("STOREFRONT_290", "Renk #RRGGBB biçiminde olmalıdır (örn. #0b6bcb).", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeCssTooLong(int max) => new("STOREFRONT_291", $"CSS en fazla {max:N0} karakter olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeCssImport => new("STOREFRONT_292", "CSS'te @import kullanılamaz: tema bütün müşteri sitelerinde açılır, dışarıdan dosya yüklenmez.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeSendIconInvalid => new("STOREFRONT_293", "Gönder simgesi geçersiz.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeDefaultLocked => new("STOREFRONT_294", "Klasik tema varsayılan temadır; silinemez ve pasif yapılamaz.", (int)HttpStatusCode.BadRequest);
    public static AppException WidgetThemeInUse(int count) => new("STOREFRONT_295", $"Bu temayı {count} şirket kullanıyor; silinemez. Seçicide görünmesin istiyorsanız pasif yapın.", (int)HttpStatusCode.Conflict);

    // ── Sohbet düğmesinin biçimi (panel) ──
    public static AppException LauncherStyleInvalid => new("STOREFRONT_068", "Seçilen sohbet düğmesi biçimi geçersiz.", (int)HttpStatusCode.BadRequest);
    public static AppException LogoUrlInvalid(int maxLength) => new("STOREFRONT_183", $"Logonun adresi geçersiz; https:// ile başlayan, en fazla {maxLength} karakterlik bir adres girin.", (int)HttpStatusCode.BadRequest);
    public static AppException PoweredByUrlInvalid(int maxLength) => new("STOREFRONT_200", $"\"Powered by\" bağlantısının adresi geçersiz; https:// ile başlayan, en fazla {maxLength} karakterlik bir adres girin.", (int)HttpStatusCode.BadRequest);
    public static AppException MessageFooterTooLong(int maxLength) => new("STOREFRONT_207", $"Mesajların sonuna eklenecek metin en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException LauncherDelayInvalid(int min, int max) => new("STOREFRONT_184", $"Karşılama balonunun süresi {min} ile {max} saniye arasında olmalıdır.", (int)HttpStatusCode.BadRequest);

    // ── KVKK aydınlatma metni (panel) ──
    public static AppException PrivacyNoticeUrlInvalid(int maxLength) => new("STOREFRONT_046", $"KVKK aydınlatma metninin adresi geçersiz; https:// ile başlayan, en fazla {maxLength} karakterlik bir adres girin.", (int)HttpStatusCode.BadRequest);
    public static AppException PrivacyConsentNeedsNotice => new("STOREFRONT_210", "KVKK onay kutusunu açmak için aydınlatma metninin adresini girin.", (int)HttpStatusCode.BadRequest);

    // ── Kritik stok (panel) ──
    public static AppException CriticalStockInvalid(int max) => new("STOREFRONT_039", $"Kritik stok 0 ile {max} arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException ShippingFeeInvalid(string reason) => new("STOREFRONT_199", $"Kargo ücreti: {reason}", (int)HttpStatusCode.BadRequest);

    // ── Gelince haber ver ──
    public static AppException StockAlertSmsTerminalRequired => new("STOREFRONT_074", "Haber SMS'lerinin gideceği terminali seçin; açık bir NetGSM ya da Telsam eklentisi gerekir.", (int)HttpStatusCode.BadRequest);
    public static AppException StockAlertUnavailable => new("STOREFRONT_154", "Haber verme isteği şu anda alınamıyor.", (int)HttpStatusCode.BadRequest);
    public static AppException StockAlertAlreadyInStock => new("STOREFRONT_155", "Seçtiğiniz ürün şu anda stokta; beklemeden alabilirsiniz.", (int)HttpStatusCode.Conflict);
    public static AppException StockAlertLimitReached(int max) => new("STOREFRONT_156", $"Bir numara ya da e-posta adresi aynı anda en fazla {max} ürün için haber bekleyebilir.", (int)HttpStatusCode.Conflict);
    /// <summary>Panel: "Gelince haber ver" / "Fiyatı düşünce haber ver"in yöntemi sms, email ya da both olmalı.</summary>
    public static AppException ProductAlertChannelInvalid => new("STOREFRONT_278", "Haber verme yöntemi geçersiz.", (int)HttpStatusCode.BadRequest);

    // ── Sipariş durumu ──
    public static AppException OrderStatusSmsTerminalRequired => new("STOREFRONT_075", "Sipariş durumu için doğrulama kodunu gönderecek SMS terminalini seçin; açık bir NetGSM ya da Telsam eklentisi gerekir.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderStatusUnavailable => new("STOREFRONT_159", "Sipariş durumu şu anda sohbetten gösterilemiyor.", (int)HttpStatusCode.BadRequest);
    public static AppException VerificationHourlyLimitReached => new("STOREFRONT_160", "Kısa sürede çok fazla kod istendi; lütfen bir saat sonra tekrar deneyin.", (int)HttpStatusCode.TooManyRequests);
    public static AppException OrderVerifyMethodInvalid => new("STOREFRONT_275", "Sipariş durumu için doğrulama yöntemi geçersiz.", (int)HttpStatusCode.BadRequest);
    /// <summary>Mağaza bu yolu kapattı (Sipariş ve Stok → Sipariş durumu sorgulama → Doğrulama yöntemi); kart yalnız açık yolu gösterir.</summary>
    public static AppException OrderVerifyMethodDisabled => new("STOREFRONT_276", "Bu doğrulama yöntemi mağazada kullanılmıyor; siparişinizi kartta gösterilen yolla doğrulayın.", (int)HttpStatusCode.BadRequest);
    /// <summary>Sipariş numarası + telefonla çok deneme yapıldı (aynı sipariş ya da aynı adres); bir süre telefonla bakılmaz.</summary>
    public static AppException OrderPhoneAttemptsExceeded => new("STOREFRONT_277", "Kısa sürede çok fazla deneme yapıldı; lütfen biraz sonra tekrar deneyin.", (int)HttpStatusCode.TooManyRequests);

    // ── Başka bir tanıma bağlı ayarlar (panel) ──
    public static AppException PhoneVerificationSmsRequired => new("STOREFRONT_197", "Siparişten önce telefon doğrulamayı açmak için şirketinize bağlı, açık bir NetGSM ya da Telsam eklentisi gerekir; kod oradan gönderilir.", (int)HttpStatusCode.BadRequest);
    public static AppException TransferFollowUpMethodRequired => new("STOREFRONT_198", "Havale takibini açmak için önce asistanın Ayarlar → Ödeme Yöntemleri bölümünden havale / EFT ile ödemeyi açın.", (int)HttpStatusCode.BadRequest);

    // ── Sipariş iptali ──
    public static AppException OrderCancelModeInvalid => new("STOREFRONT_079", "İptalin nasıl yapılacağını seçin: hemen iptal ya da iptal talebi.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderCancelStatusInvalid => new("STOREFRONT_080", "İptal edilebilecek sipariş durumlarını listeden seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderCancelStatusRequired => new("STOREFRONT_251", "Müşterinin hangi durumdaki siparişleri iptal edebileceğini seçin; en az bir durum seçilmelidir.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderCancelPermissionRequired(string site) => new("STOREFRONT_252", $"Bağlantınızın {site} üzerinde sipariş iptal etme izni yok. {site} panelinde bu bağlantı için açtığınız özel uygulamaya siparişleri yazma (write_orders) iznini verip tekrar kaydedin ya da \"Bana iptal talebi gelsin\" seçeneğini kullanın.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderCancelSiteUnreachable(string site) => new("STOREFRONT_253", $"{site} mağazanıza şu anda ulaşılamadığı için iptal izni kontrol edilemedi; biraz sonra tekrar deneyin.", (int)HttpStatusCode.ServiceUnavailable);
    public static AppException OrderCancelUnavailable => new("STOREFRONT_161", "Sipariş şu anda sohbetten iptal edilemiyor; mağazayla iletişime geçebilirsiniz.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderCancelFailed => new("STOREFRONT_162", "Siparişiniz şu anda iptal edilemedi. Biraz sonra tekrar deneyin ya da mağazayla iletişime geçin.", (int)HttpStatusCode.BadGateway);
    public static AppException OrderCancelInProgress => new("STOREFRONT_163", "Bu siparişin iptali şu anda işleniyor; birazdan durumunu yeniden sorabilirsiniz.", (int)HttpStatusCode.Conflict);

    // ── İade / değişim talebi ──
    /// <summary>Talepler Sipariş Takip &amp; İade'de görülür ve sonuçlandırılır; şirket onu kullanamıyorsa özellik açılamaz.</summary>
    public static AppException OrderReturnAppRequired => new("STOREFRONT_191", "Sohbetten iade talebi almak için Sipariş Takip & İade uygulamasının lisansı gerekir; talepler orada görülür ve sonuçlandırılır.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderReturnSiteNotInUse => new("STOREFRONT_192", "Bu site Sipariş Takip & İade'de kapalı. Önce Sipariş Takip & İade → Ayarlar'dan siteyi açın.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderReturnNotSupported => new("STOREFRONT_254", "Sohbetten iade ve değişim talebi bu sitede alınamıyor; Sipariş Takip & İade bugün Ticimax ve ikas sitelerinde çalışır.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderReturnUnavailable => new("STOREFRONT_185", "Şu anda sohbetten iade talebi oluşturulamıyor; mağazayla iletişime geçebilirsiniz.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderReturnFailed => new("STOREFRONT_186", "Talebiniz şu anda tamamlanamadı. Biraz sonra tekrar deneyin ya da mağazayla iletişime geçin.", (int)HttpStatusCode.BadGateway);
    /// <summary>Talep Sipariş Takip &amp; İade'nin bir kuralına takıldı (süre, adet, IBAN, fotoğraf…); neden ziyaretçiye yazılır.</summary>
    public static AppException OrderReturnRejected(string reason) => new("STOREFRONT_188", reason, (int)HttpStatusCode.BadRequest);
    public static AppException OrderReturnLinesRequired => new("STOREFRONT_187", "İade etmek ya da değiştirmek istediğiniz ürünü seçin.", (int)HttpStatusCode.BadRequest);

    // ── Yetkiliye bildirme (sohbet içi) ──
    /// <summary>Mağaza bildirimi kapattı; önceden gösterilmiş kartın düğmesine basıldı.</summary>
    public static AppException OperatorRequestUnavailable => new("STOREFRONT_169", "Şu anda buradan yetkiliye bildirim gönderilemiyor; mağazanın iletişim kanallarını kullanabilirsiniz.", (int)HttpStatusCode.Conflict);
    public static AppException OperatorWaitMinutesInvalid(int min, int max) => new("STOREFRONT_189", $"İdare etme modunun süresi {min} ile {max} dakika arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException OperatorWaitMessageTooLong(int maxLength) => new("STOREFRONT_190", $"İdare etme mesajı en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);

    // ── Fiyatı düşünce haber ver ──
    public static AppException PriceAlertOutOfStock => new("STOREFRONT_165", "Bu ürün şu anda stokta olmadığı için fiyatı takip edilemiyor.", (int)HttpStatusCode.Conflict);

    // ── SMS Raporu (panel) ──
    public static AppException SmsReportRangeInvalid(int maxDays) => new("STOREFRONT_076", $"Başlangıç tarihi bitişten sonra olamaz; rapor en fazla {maxDays} günlük olabilir.", (int)HttpStatusCode.BadRequest);

    // ── Raporlar (panel) ──
    public static AppException ReportRangeInvalid(int maxDays) => new("STOREFRONT_230", $"Başlangıç tarihi bitişten sonra olamaz; rapor en fazla {maxDays} günlük olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException ReportMinutesPerReplyInvalid(decimal min, decimal max) => new("STOREFRONT_231", $"Bir cevabın süresi {min:0.#} ile {max:0.#} dakika arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException ReportMonthlyWorkHoursInvalid(int min, int max) => new("STOREFRONT_232", $"Aylık çalışma saati {min} ile {max} arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException ReportHourlyCostInvalid(decimal max) => new("STOREFRONT_233", $"Saatlik maliyet 0 ile {max:N0} TL arasında olmalıdır.", (int)HttpStatusCode.BadRequest);

    // ── Havale takibi (panel) ──
    public static AppException CartReminderHoursInvalid(int min, int max) => new("STOREFRONT_170", $"Sepet hatırlatması {min} ile {max} saat arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException PageTeaserInvalid => new("STOREFRONT_172", "Balonun gösterileceği sayfa tanınmadı.", (int)HttpStatusCode.BadRequest);
    public static AppException PageTeaserDelayInvalid(int min, int max) => new("STOREFRONT_173", $"Balonun çıkacağı süre {min} ile {max} saniye arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException PageTeaserTextTooLong(int maxLength) => new("STOREFRONT_174", $"Balon yazısı en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException CouponCodeRequired => new("STOREFRONT_175", "Verilecek kuponun kodunu yazın.", (int)HttpStatusCode.BadRequest);
    public static AppException CouponCodeInvalid(int maxLength) => new("STOREFRONT_176", $"Kupon kodu boşluk içeremez ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
    public static AppException CouponRuleRequired => new("STOREFRONT_177", "Kuponun kime verileceğini seçin: sepet tutarı, kararsız ziyaretçi ya da ikisi.", (int)HttpStatusCode.BadRequest);
    public static AppException CouponMinCartTotalInvalid => new("STOREFRONT_178", "Kupon için sepet tutarı 0'dan büyük ve en fazla 1.000.000 TL olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CouponDiscountTypeInvalid => new("STOREFRONT_179", "Kuponun indirimi yüzde ya da tutar olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException CouponNotUsable(string reason) => new("STOREFRONT_180", $"Kupon kullanılamıyor. {reason}", (int)HttpStatusCode.BadRequest);
    public static AppException CouponNotSupported => new("STOREFRONT_181", "Bu sitenin kuponları okunamadığı için asistan kupon veremez.", (int)HttpStatusCode.BadRequest);
    public static AppException CouponSiteUnreachable => new("STOREFRONT_182", "Sitenize şu anda ulaşılamadığı için kupon kontrol edilemedi; biraz sonra tekrar deneyin.", (int)HttpStatusCode.BadGateway);
    public static AppException CartReminderLinkInvalid => new("STOREFRONT_171", "Bu bağlantının süresi dolmuş. Beğendiğiniz ürünleri buradan yeniden sepete ekleyebilirsiniz.", (int)HttpStatusCode.NotFound);
    public static AppException TransferReminderHoursInvalid(int min, int max) => new("STOREFRONT_166", $"Ödeme hatırlatması {min} ile {max} saat arasında olmalıdır.", (int)HttpStatusCode.BadRequest);

    // ── Beden önerisi (sohbet içi) ──
    public static AppException SizeInputInvalid(string message) => new("STOREFRONT_157", message, (int)HttpStatusCode.BadRequest);
    public static AppException SizeAdviceUnavailable(string message) => new("STOREFRONT_158", message, (int)HttpStatusCode.BadRequest);
    /// <summary>Önbellekte kalmış eski widget bedeni sohbet dışında sorarsa; mesajı ziyaretçi görür.</summary>

    // Tahmini görsel ("üzerimde nasıl durur")
    public static AppException TryOnDailyLimitInvalid(int min, int max) => new("STOREFRONT_201", $"Günlük görsel sınırı {min} ile {max} arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
    public static AppException TryOnUnavailable => new("STOREFRONT_202", "Tahmini görsel şu anda oluşturulamıyor.", (int)HttpStatusCode.BadRequest);
    public static AppException TryOnDailyLimitReached => new("STOREFRONT_203", "Bugün için tahmini görsel sınırına ulaştık; yarın yeniden deneyebilirsiniz.", (int)HttpStatusCode.TooManyRequests);
    public static AppException TryOnInProgress => new("STOREFRONT_204", "Önceki görseliniz hazırlanıyor; bitince yenisini isteyebilirsiniz.", (int)HttpStatusCode.Conflict);
    public static AppException TryOnProductUnsupported => new("STOREFRONT_205", "Bu ürün için tahmini görsel oluşturulamıyor.", (int)HttpStatusCode.BadRequest);
    public static AppException TryOnInputInvalid(string message) => new("STOREFRONT_206", message, (int)HttpStatusCode.BadRequest);

    // ── Çalışma şekli ve talepler ──
    public static AppException AssistantModeInvalid => new("STOREFRONT_260", "Sitenizin ne yaptığını listeden seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException OwnSiteUnavailable => new("STOREFRONT_261", "\"Kendi Sitem\" seçeneği şu anda kullanılamıyor; lütfen destek ile görüşün.", (int)HttpStatusCode.Conflict);
    public static AppException LeadFormUnavailable => new("STOREFRONT_262", "Talep formu şu anda kullanılamıyor.", (int)HttpStatusCode.BadRequest);
    public static AppException LeadLimitReached => new("STOREFRONT_263", "Talebinizi aldık; ekibimiz sizinle iletişime geçecek. Eklemek istediklerinizi bu sohbete yazabilirsiniz.", (int)HttpStatusCode.TooManyRequests);
    public static AppException LeadNotFound => new("STOREFRONT_264", "Talep bulunamadı.", (int)HttpStatusCode.NotFound);
    public static AppException LeadStatusInvalid => new("STOREFRONT_265", "Talebin durumunu listeden seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException DeliveryEstimateUnavailable => new("STOREFRONT_269", "Tahmini teslim tarihi şu an gösterilemiyor.", (int)HttpStatusCode.BadRequest);
    public static AppException DeliveryCityInvalid => new("STOREFRONT_270", "Teslimat ilini listeden seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException DeliveryEstimateSettingsInvalid(string reason) => new("STOREFRONT_271", reason, (int)HttpStatusCode.BadRequest);
    public static AppException CombinationUnavailable => new("STOREFRONT_272", "Kombin önerisi şu an gösterilemiyor.", (int)HttpStatusCode.BadRequest);
    public static AppException CombinationNotFound => new("STOREFRONT_273", "Bu ürün için şu an önerebileceğimiz bir kombin yok. Merak ettiğiniz bir şey varsa buradan yazabilirsiniz.", (int)HttpStatusCode.NotFound);

    // ── Sepet (sohbet içi) ──
    /// <summary>Widget'ın bağlı olduğu platforma sipariş yazılamıyor (ürün danışmanı); sepet ve sipariş düğmeleri gösterilmez.</summary>
    public static AppException OrderingNotAvailable => new("STOREFRONT_144", "Sohbetten sipariş alınmıyor; ürünü sitedeki sayfasından satın alabilirsiniz.", (int)HttpStatusCode.BadRequest);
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
    public static AppException PaymentLimitExceeded(string name, string limit) => new("STOREFRONT_168", $"{name} en fazla {limit} tutarındaki siparişlerde kullanılabilir; sepetiniz bu tutarı aşıyor. Başka bir ödeme yöntemi seçin ya da sepetinizi azaltın.", (int)HttpStatusCode.BadRequest);
    public static AppException CheckoutCustomerRequired => new("STOREFRONT_119", "Önce ad, soyad ve iletişim bilgilerinizi girin.", (int)HttpStatusCode.BadRequest);
    public static AppException PhoneVerificationRequired => new("STOREFRONT_120", "Önce telefonunuza gönderilen kodu girin.", (int)HttpStatusCode.BadRequest);
    public static AppException VerificationCodeInvalid => new("STOREFRONT_121", "Kod hatalı; tekrar deneyin.", (int)HttpStatusCode.BadRequest);
    public static AppException VerificationCodeExpired => new("STOREFRONT_122", "Kodun süresi doldu; yeni kod isteyin.", (int)HttpStatusCode.BadRequest);
    public static AppException VerificationAttemptsExceeded => new("STOREFRONT_123", "Çok fazla hatalı deneme yapıldı; yeni kod isteyin.", (int)HttpStatusCode.TooManyRequests);
    public static AppException VerificationSendLimitReached => new("STOREFRONT_124", "Bu sohbette en fazla 3 kod gönderilebilir.", (int)HttpStatusCode.TooManyRequests);
    public static AppException VerificationSendFailed => new("STOREFRONT_125", "Doğrulama kodu gönderilemedi; biraz sonra tekrar deneyin.", (int)HttpStatusCode.BadGateway);
    public static AppException CheckoutAddressRequired => new("STOREFRONT_126", "Önce teslimat adresinizi girin.", (int)HttpStatusCode.BadRequest);
    public static AppException SavedAddressUnavailable => new("STOREFRONT_138", "Kayıtlı adresiniz şu anda okunamıyor; yeni adres girerek devam edebilirsiniz.", (int)HttpStatusCode.BadRequest);
    public static AppException CheckoutPaymentRequired => new("STOREFRONT_127", "Önce ödeme yöntemini seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException StockCheckFailed => new("STOREFRONT_133", "Stok şu anda kontrol edilemiyor, bu yüzden sipariş verilmedi. Lütfen biraz sonra tekrar deneyin.", (int)HttpStatusCode.BadGateway);
    public static AppException OrderGatewayNotSupported(string code) => new("STOREFRONT_128", $"Bu e-ticaret sitesinde sohbetten sipariş alınamıyor: {code}", (int)HttpStatusCode.BadRequest);
    public static AppException OrderWritePermissionRequired(string site) => new("STOREFRONT_193", $"Bağlantınızın {site} üzerinde sipariş açma izni yok. {site} panelinde bu bağlantı için açtığınız özel uygulamaya siparişleri yazma iznini verip tekrar deneyin.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderSalesChannelMissing(string site) => new("STOREFRONT_194", $"{site} mağazanızda açık bir web sitesi satış kanalı bulunamadı; sohbetten verilen siparişler web sitenize yazılır.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderPaymentMethodsMissing(string site, string names) => new("STOREFRONT_195", $"{site} mağazanızda bu ödeme yöntemleri yok: {names}. Sunacaksanız {site} panelinizden ekleyin, sunmayacaksanız asistanın Ayarlar → Ödeme Yöntemleri bölümünden kapatıp tekrar deneyin.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderSiteUnreachable(string site) => new("STOREFRONT_196", $"{site} mağazanıza şu anda ulaşılamadığı için sipariş ayarı kontrol edilemedi; biraz sonra tekrar deneyin.", (int)HttpStatusCode.ServiceUnavailable);
    public static AppException OrderApiVersionUnsupported(string site) => new("STOREFRONT_274", $"{site} mağazanızın bağlantısı sipariş açmayı desteklemiyor (eski API sürümü). Eklentiler'deki {site} bağlantınızın API sürümünü güncelleyip tekrar deneyin.", (int)HttpStatusCode.BadRequest);
    public static AppException OrderStatusNotSupported(string site) => new("STOREFRONT_241", $"{site} sitelerinde sipariş durumu sohbetten sorgulanamıyor; sipariş durumu sorgulamayı kapatıp kaydedin.", (int)HttpStatusCode.BadRequest);
    public static AppException CityUnknown => new("STOREFRONT_130", "İli listeden seçin.", (int)HttpStatusCode.BadRequest);
    public static AppException DistrictUnknown(string city) => new("STOREFRONT_131", $"İlçeyi listeden seçin ({city}).", (int)HttpStatusCode.BadRequest);
    public static AppException QuarterUnknown(string district) => new("STOREFRONT_132", $"Mahalleyi listeden seçin ({district}).", (int)HttpStatusCode.BadRequest);

    public static AppException OrderInProgress => new("STOREFRONT_153", "Siparişiniz şu anda işleniyor; sonucu birazdan bu sohbette görünecek.", (int)HttpStatusCode.Conflict);
}
