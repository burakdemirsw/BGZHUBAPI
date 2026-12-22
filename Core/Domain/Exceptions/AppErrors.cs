using System;
using System.Collections.Generic;
using System.Net;

namespace Domain.Exceptions
{
    /// <summary>
    /// Uygulama genelinde kullanılan merkezi hata tanımları.
    /// Yeni hata eklemek için bu sınıfa bir AppException alanı ekleyin.
    /// </summary>
    public static class AppErrors
    {
        // ── Auth ──
        public static AppException InvalidCredentials => new("AUTH_001", "E-posta veya şifre hatalı.", (int)HttpStatusCode.Unauthorized);
        public static AppException UserBlocked => new("AUTH_002", "Kullanıcı hesabı engellenmiştir.", (int)HttpStatusCode.Forbidden);
        public static AppException EmailAlreadyExists => new("AUTH_003", "Bu e-posta adresine ait kullanıcı bulunmaktadır.", (int)HttpStatusCode.Conflict);
        public static AppException InvalidRefreshToken => new("AUTH_004", "Geçersiz veya süresi dolmuş refresh token.", (int)HttpStatusCode.Unauthorized);
        public static AppException InvalidApplication => new("AUTH_005", "Uygulama bulunamadı veya pasif.", (int)HttpStatusCode.BadRequest);
        public static AppException ApplicationAccessDenied => new("AUTH_006", "Kullanıcının bu uygulamaya erişim yetkisi yok.", (int)HttpStatusCode.Forbidden);
        public static AppException SystemAdminRequired => new("AUTH_007", "Bu işlemi yalnız Sistem Yöneticisi yapabilir.", (int)HttpStatusCode.Forbidden);
        public static AppException IpBlocked => new("AUTH_008", "Erişim engellendi.", (int)HttpStatusCode.Forbidden);

        // ── İki adımlı giriş (e-posta kodu) ──
        public static AppException TwoFactorCodeInvalid => new("AUTH_009", "Doğrulama kodu hatalı. Kodu kontrol edip yeniden deneyin.", (int)HttpStatusCode.BadRequest);

        /// <summary>Yarım kalan giriş artık geçerli değil (410): istemci e-posta / şifre adımına döner.</summary>
        public static AppException TwoFactorExpired => new("AUTH_010", "Doğrulama süresi doldu. Lütfen yeniden giriş yapın.", (int)HttpStatusCode.Gone);
        public static AppException TwoFactorAttemptsExceeded => new("AUTH_011", "Bu kod için deneme hakkı bitti. Yeni kod isteyin.", (int)HttpStatusCode.TooManyRequests);
        public static AppException TwoFactorTooFrequent => new("AUTH_012", "Yeni kod istemeden önce biraz bekleyin.", (int)HttpStatusCode.TooManyRequests);
        public static AppException TwoFactorLocked => new("AUTH_013", "Çok fazla hatalı kod girildi. Lütfen bir saat sonra yeniden deneyin.", (int)HttpStatusCode.TooManyRequests);
        public static AppException TwoFactorMailFailed => new("AUTH_014", "Doğrulama kodu e-postanıza gönderilemedi. Biraz sonra yeniden deneyin; sürerse yöneticinize başvurun.", (int)HttpStatusCode.ServiceUnavailable);

        /// <summary>Kod hatalı, süresi / deneme hakkı dolmuş ya da adres kayıtlı değil: hangisi olduğu söylenmez.</summary>
        public static AppException PasswordResetCodeInvalid => new("AUTH_015", "Kod hatalı ya da süresi dolmuş. Kodu kontrol edin ya da yeni kod isteyin.", (int)HttpStatusCode.BadRequest);

        /// <summary>Kullanıcının hiçbir rolünde ekranın menüsü yok; ekrana bağlı kayıt yapılamaz.</summary>
        public static AppException MenuAccessDenied => new("AUTH_016", "Bu ekranda değişiklik yapma yetkiniz yok. Yöneticinizden rolünüze ekranın menüsünü eklemesini isteyin.", (int)HttpStatusCode.Forbidden);

        /// <summary>Hesaba başka bir cihazdan girildi; bu token artık geçersiz. Client giriş ekranına döner.</summary>
        public static AppException SessionReplaced => new("AUTH_017", "Hesabınıza başka bir cihazdan giriş yapıldığı için bu cihazdaki oturumunuz kapatıldı.", (int)HttpStatusCode.Unauthorized);

        /// <summary>Şifre değişince hesap bütün cihazlarda kapanır; client giriş ekranına döner.</summary>
        public static AppException SessionClosedByPasswordChange => new("AUTH_018", "Şifreniz değiştirildiği için oturumunuz kapatıldı. Yeni şifrenizle giriş yapın.", (int)HttpStatusCode.Unauthorized);

        /// <summary>
        /// Aynı e-postaya art arda yanlış şifre girildi; giriş <paramref name="wait"/> kadar bekletilir (IP'den bağımsız, süreler
        /// <c>LoginAttemptGuard</c>'da). Kalan süre <see cref="AppException.RetryAfterSeconds"/>'tadır.
        /// </summary>
        public static AppException LoginAttemptsExceeded(TimeSpan wait) => new("AUTH_019", $"Çok fazla hatalı giriş denemesi yapıldı. Lütfen {WaitText(wait)} sonra yeniden deneyin ya da şifrenizi sıfırlayın.", (int)HttpStatusCode.TooManyRequests)
        {
            RetryAfterSeconds = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds))
        };

        /// <summary>Yanlış şifre; bekleme başlamadan önce kalan deneme hakkı az kaldıysa kullanıcıya söylenir.</summary>
        public static AppException InvalidCredentialsWithAttemptsLeft(int attemptsLeft) => new("AUTH_001", $"E-posta veya şifre hatalı. {attemptsLeft} deneme hakkınız kaldı; sonra giriş bir süre bekletilecek.", (int)HttpStatusCode.Unauthorized);

        private static string WaitText(TimeSpan wait) => wait.TotalSeconds < 60
            ? $"{Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds))} saniye"
            : $"{(int)Math.Ceiling(wait.TotalMinutes)} dakika";

        // ── User ──
        public static AppException UserNotFound => new("USER_001", "Kullanıcı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException UserMailAlreadyConfirmed => new("USER_002", "Kullanıcı e-postası zaten onaylanmış.", (int)HttpStatusCode.BadRequest);
        public static AppException UserMailConfirmTokenInvalid => new("USER_003", "Geçersiz veya süresi dolmuş e-posta onay tokeni.", (int)HttpStatusCode.BadRequest);
        public static AppException MailConfirmSendFailed => new("USER_004", "E-posta onay maili gönderilemedi.", (int)HttpStatusCode.InternalServerError);
        public static AppException UserCannotDeleteSelf => new("USER_005", "Kendi kullanıcınızı silemezsiniz.", (int)HttpStatusCode.BadRequest);

        /// <summary>Kullanıcıya bağlı geçmiş kayıtlar (mesaj, konuşma, talep, davet ...) silmeyi engelliyor.</summary>
        public static AppException UserHasRelatedRecords => new("USER_006", "Kullanıcıya bağlı kayıtlar (mesaj, konuşma, talep vb.) olduğu için silinemez. Kullanıcıyı pasife alabilirsiniz.", (int)HttpStatusCode.Conflict);

        /// <summary>Yeni şifre <c>Application.Helpers.PasswordPolicy</c> kuralına uymuyor.</summary>
        public static AppException NewPasswordInvalid(int min, int max) => new("USER_007", $"Şifre {min} ile {max} karakter arasında olmalı; en az bir büyük harf, bir küçük harf ve bir rakam içermelidir.", (int)HttpStatusCode.BadRequest);

        /// <summary>Yönetici kendi şifresini kullanıcı yönetiminden sıfırlayamaz.</summary>
        public static AppException UserCannotResetOwnPassword => new("USER_008", "Kendi şifrenizi buradan değiştiremezsiniz.", (int)HttpStatusCode.BadRequest);

        // ── Role ──
        public static AppException RoleNotFound => new("ROLE_001", "Rol bulunamadı.", (int)HttpStatusCode.NotFound);

        /// <summary>Yeni kullanıcıya verilen rol (Şirket Yöneticisi) silinmiş ya da adı değişmiş; kullanıcı menüsüz açılmasın diye kayıt durur.</summary>
        public static AppException DefaultRoleNotFound => new("ROLE_002", "Yeni kullanıcıya verilecek Şirket Yöneticisi rolü tanımlı değil. Sistem Yöneticisi'ne başvurun.", (int)HttpStatusCode.InternalServerError);

        // ── Menu ──
        public static AppException MenuNotFound => new("MENU_001", "Menü bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException MenuArrangeEmpty => new("MENU_002", "Kaydedilecek menü değişikliği yok.", (int)HttpStatusCode.BadRequest);
        public static AppException MenuNameInvalid => new("MENU_003", "Menü adı boş olamaz ve en fazla 100 karakter olabilir.", (int)HttpStatusCode.BadRequest);

        // ── RoleMenu ──
        public static AppException RoleMenuNotFound => new("ROLEMENU_001", "Rol-Menü ilişkisi bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── RoleUser ──
        public static AppException RoleUserNotFound => new("ROLEUSER_001", "Rol-Kullanıcı ilişkisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException RoleAssignmentDenied => new("ROLEUSER_002", "Kullanıcılara rol verme yetkiniz yok. Bunu yalnız Şirket Yöneticisi yapabilir.", (int)HttpStatusCode.Forbidden);
        public static AppException SystemAdminRoleProtected => new("ROLEUSER_003", "Sistem Yöneticisi rolünü yalnız Sistem Yöneticisi verebilir ya da kaldırabilir.", (int)HttpStatusCode.Forbidden);

        // ── Company ──
        public static AppException CompanyNotFound => new("COMPANY_001", "Şirket bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException CompanyAccessDenied => new("COMPANY_002", "Bu şirketin kayıtlarına erişim yetkiniz yok.", (int)HttpStatusCode.Forbidden);
        public static AppException CompanyReportRangeInvalid(int maxDays) => new("COMPANY_REPORT_001", $"Başlangıç tarihi bitiş tarihinden sonra olamaz ve dönem en fazla {maxDays} gün olabilir.", (int)HttpStatusCode.BadRequest);
        /// <summary>Şirketin firma veritabanı durdurulmuş (bakım / taşıma); ana veritabanına düşülmez.</summary>
        public static AppException CompanyDatabaseSuspended => new("COMPANY_003", "Firmanızın verileri şu an bakımda. Lütfen biraz sonra tekrar deneyin.", (int)HttpStatusCode.ServiceUnavailable);
        /// <summary>Şirketin aktif firma veritabanı yok: WMS verisi yalnız firma veritabanında durur.</summary>
        public static AppException CompanyDatabaseMissing => new("COMPANY_004", "Firmanız için depo yönetimi henüz kurulmadı.", (int)HttpStatusCode.Conflict);

        // ── Item ──
        public static AppException ItemNotFound => new("ITEM_001", "Ürün bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Application ──
        public static AppException ApplicationNotFound => new("APP_001", "Uygulama bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ApplicationUserNotFound => new("APP_002", "Uygulama-Kullanıcı ilişkisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ApplicationPropertyNotFound => new("APP_003", "Uygulama özelliği bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ApplicationCodeAlreadyExists => new("APP_004", "Bu koda sahip bir uygulama zaten var.", (int)HttpStatusCode.Conflict);
        public static AppException ApplicationUserAlreadyExists => new("APP_005", "Kullanıcı bu uygulamaya zaten bağlı.", (int)HttpStatusCode.Conflict);
        public static AppException ApplicationHasUsers => new("APP_006", "Kullanıcısı olan uygulama silinemez.", (int)HttpStatusCode.Conflict);

        // ── IntegrationType ──
        public static AppException IntegrationTypeNotFound => new("INTEGRATION_TYPE_001", "Entegrasyon türü bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── IntegrationConnectionType ──
        public static AppException IntegrationConnectionTypeNotFound => new("INTEGRATION_CONN_TYPE_001", "Entegrasyon bağlantı türü bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── IntegrationConnection ──
        public static AppException IntegrationConnectionNotFound => new("INTEGRATION_CONN_001", "Entegrasyon bağlantısı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── IntegrationProperty ──
        public static AppException IntegrationPropertyXmlUrlNotFound => new("INTEGRATION_PROP_001", "Entegrasyon için Xml_Url özelliği bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── IntegrationSocialMediaAccount ──
        public static AppException IntegrationSocialMediaAccountNotFound => new("INTEGRATION_SOCIAL_001", "Entegrasyon sosyal medya hesabı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── UserIntegrationUserSocialMediaAccount ──
        public static AppException UserIntegrationUserSocialMediaAccountNotFound => new("USER_INTEGRATION_SOCIAL_001", "Kullanıcı entegrasyon sosyal medya hesabı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Address ──
        public static AppException CountryNotFound => new("ADDRESS_001", "Ülke bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException CityNotFound => new("ADDRESS_002", "Şehir bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException DistrictNotFound => new("ADDRESS_003", "İlçe bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── MailSetting ──
        public static AppException MailSettingNotFound => new("MAIL_001", "Mail ayarı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException MailSettingBlocked => new("MAIL_002", "Mail ayarı engellenmiştir.", (int)HttpStatusCode.Forbidden);
        public static AppException MailDefaultAccountMissing => new("MAIL_003", "Mail gönderimi şu an kapalı: gönderen mail hesabı tanımlı değil. Sistem yöneticinize başvurun.", (int)HttpStatusCode.ServiceUnavailable);

        // ── Müşteri mailleri (şablon, toplu gönderim, listeden çıkma) ──
        public static AppException MailTemplateNotFound => new("MAIL_010", "Mail şablonu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException MailCampaignNotFound => new("MAIL_011", "Gönderim bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException MailNameInvalid(int maxLength) => new("MAIL_012", $"Ad boş olamaz ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
        public static AppException MailCategoryInvalid => new("MAIL_013", "Mail türünü seçin.", (int)HttpStatusCode.BadRequest);
        public static AppException MailContentInvalid(int maxSubject, int maxBody, int maxButton) => new("MAIL_014", $"Konu, başlık ve metin zorunludur (konu ve başlık en fazla {maxSubject}, metin {maxBody}, düğme yazısı {maxButton} karakter).", (int)HttpStatusCode.BadRequest);
        public static AppException MailButtonIncomplete => new("MAIL_015", "Düğme için hem yazı hem adres girin ya da ikisini de boş bırakın.", (int)HttpStatusCode.BadRequest);
        public static AppException MailUrlInvalid(string message) => new("MAIL_016", message, (int)HttpStatusCode.BadRequest);
        public static AppException MailVariableUnknown(string name) => new("MAIL_017", $"Bu mailde kullanılamayan alan: {{{{{name}}}}}", (int)HttpStatusCode.BadRequest);
        public static AppException MailAudienceInvalid => new("MAIL_018", "Mailin kime gideceğini seçin.", (int)HttpStatusCode.BadRequest);
        public static AppException MailAudienceEmpty => new("MAIL_019", "Seçilen kitlede mail gönderilebilecek kimse yok.", (int)HttpStatusCode.BadRequest);
        public static AppException MailCampaignNotDraft => new("MAIL_020", "Yalnız taslak hâlindeki gönderim değiştirilebilir, gönderilebilir ya da silinebilir.", (int)HttpStatusCode.Conflict);
        public static AppException MailScheduleInvalid => new("MAIL_021", "Gönderim zamanı ileri bir tarih olmalı (en fazla bir yıl sonrası).", (int)HttpStatusCode.BadRequest);
        public static AppException MailCampaignNotCancellable => new("MAIL_022", "Bu gönderim durdurulamaz.", (int)HttpStatusCode.Conflict);
        public static AppException MailCampaignNotRetryable => new("MAIL_023", "Yalnız tamamlanmış gönderimde yeniden denenebilir.", (int)HttpStatusCode.Conflict);
        public static AppException MailCampaignChanged => new("MAIL_024", "Gönderimin durumu bu arada değişti; listeyi yenileyip tekrar deneyin.", (int)HttpStatusCode.Conflict);
        public static AppException MailTestFailed => new("MAIL_025", "Deneme maili gönderilemedi; Mail Ayarları'ndaki varsayılan hesabı kontrol edin.", (int)HttpStatusCode.BadGateway);
        public static AppException MailUnsubscribeLinkInvalid => new("MAIL_026", "Bağlantı geçersiz. Size gelen en son e-postadaki bağlantıyı kullanın.", (int)HttpStatusCode.NotFound);

        // ── ReleaseNote ──
        public static AppException ReleaseNoteNotFound => new("RELNOTE_001", "Sürüm notu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ReleaseNoteAlreadyExists => new("RELNOTE_002", "Bu sürümün notu zaten var; listeden düzenleyin.", (int)HttpStatusCode.Conflict);
        public static AppException ReleaseNoteInvalidTarget => new("RELNOTE_003", "Uygulama \"Client\" ya da \"Api\" olmalı.", (int)HttpStatusCode.BadRequest);
        public static AppException ReleaseNoteInvalidVersion => new("RELNOTE_004", "Sürüm numarası 1.0.0.12 biçiminde olmalı.", (int)HttpStatusCode.BadRequest);
        public static AppException ReleaseNoteContentRequired => new("RELNOTE_005", "Not metni boş olamaz.", (int)HttpStatusCode.BadRequest);

        // ── SiteReference (ana sayfadaki referanslar) ──
        public static AppException SiteReferenceNotFound => new("SITEREF_001", "Referans bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException SiteReferenceAlreadyExists => new("SITEREF_002", "Bu adda bir referans zaten var.", (int)HttpStatusCode.Conflict);
        public static AppException SiteReferenceNameInvalid(int maxLength) => new("SITEREF_003", $"Firma adı boş olamaz ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
        public static AppException SiteReferenceSiteUrlInvalid => new("SITEREF_004", "Site adresi http:// ya da https:// ile başlayan geçerli bir adres olmalı.", (int)HttpStatusCode.BadRequest);
        public static AppException SiteReferenceLogoUrlInvalid => new("SITEREF_005", "Logo adresi https:// ile başlayan geçerli bir adres olmalı.", (int)HttpStatusCode.BadRequest);
        public static AppException SiteReferenceKindInvalid => new("SITEREF_006", "Tür referans ya da iş ortağı olmalı.", (int)HttpStatusCode.BadRequest);
        public static AppException SiteReferencePartnerTitleInvalid(int maxLength) => new("SITEREF_007", $"İş ortağının yazısı boş olamaz ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);

        // ── SocialMedia ──
        public static AppException SocialMediaAccountNotFound => new("SOCIALMEDIA_001", "Sosyal medya hesabı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException SocialMediaDescriptionNotFound => new("SOCIALMEDIA_002", "Sosyal medya açıklaması bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException SocialMediaPropertyNotFound => new("SOCIALMEDIA_003", "Sosyal medya özelliği bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Message ──
        public static AppException MessageNotFound => new("MESSAGE_001", "Mesaj bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── MessageReactionReason ──
        public static AppException MessageReactionReasonNotFound => new("MESSAGE_002", "Mesaj geri bildirim gerekçesi bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── AiMessage ──
        public static AppException AiMessageNotFound => new("AI_003", "AI mesajı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── AiModel ──
        public static AppException AiModelNotFound => new("AI_004", "AI modeli bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── AiProvider ──
        public static AppException AiProviderNotFound => new("AI_005", "AI sağlayıcı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── AiProviderSetting / AiProviderSettingDefinition ──
        public static AppException AiProviderSettingNotFound => new("AI_007", "AI sağlayıcı ayarı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException AiProviderSettingAlreadyExists => new("AI_015", "Bu sağlayıcı için bu ayar zaten tanımlı.", (int)HttpStatusCode.Conflict);
        public static AppException AiProviderSettingDefinitionNotFound => new("AI_016", "AI sağlayıcı ayar tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException AiProviderSettingDefinitionKeyAlreadyExists => new("AI_017", "Bu sağlayıcı için bu ayar anahtarı zaten mevcut.", (int)HttpStatusCode.Conflict);

        // ── AiModelSetting / AiModelSettingDefinition ──
        public static AppException AiModelSettingNotFound => new("AI_018", "AI model ayarı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException AiModelSettingAlreadyExists => new("AI_019", "Bu model için bu ayar zaten tanımlı.", (int)HttpStatusCode.Conflict);
        public static AppException AiModelSettingDefinitionNotFound => new("AI_020", "AI model ayar tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException AiModelSettingDefinitionKeyAlreadyExists => new("AI_021", "Bu model için bu ayar anahtarı zaten mevcut.", (int)HttpStatusCode.Conflict);

        // ── Ai ayar ortak ──
        public static AppException AiSettingKeyRequired => new("AI_022", "Ayar anahtarı (Key) zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException AiSettingDefinitionOwnerMismatch => new("AI_023", "Ayar tanımı seçilen sağlayıcıya/modele ait değil.", (int)HttpStatusCode.BadRequest);

        // ── AiToolGap / AiToolGapReason ──
        public static AppException AiToolGapNotFound => new("AI_024", "Tool yetersizlik kaydı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException AiToolGapReasonNotFound => new("AI_025", "Tool yetersizlik türü bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── KnowledgeBase (ortak bilgi bankası) ──
        public static AppException KnowledgeBaseEntryNotFound => new("KNOWLEDGE_001", "Bilgi bankası kaydı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException KnowledgeBaseInvalidRequest(string message) => new("KNOWLEDGE_002", message, (int)HttpStatusCode.BadRequest);
        public static AppException KnowledgeBaseAccessDenied => new("KNOWLEDGE_003", "Kullanıcının şirketi bulunamadı; bilgi bankası açılamaz.", (int)HttpStatusCode.Forbidden);
        public static AppException KnowledgeBaseTypeNotFound => new("KNOWLEDGE_004", "Bilgi bankası tipi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException AiMemoryNotFound => new("KNOWLEDGE_005", "Hafıza kaydı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException KnowledgeBaseDraftModelMissing => new("KNOWLEDGE_006", "AI modeli tanımlı değil; uygulamanın Ayarlar ekranındaki Yapay Zekâ bölümünden model seçilmeli.", (int)HttpStatusCode.BadRequest);
        public static AppException KnowledgeBaseDraftFailed => new("KNOWLEDGE_007", "AI metni hazırlayamadı; biraz sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException KnowledgeBaseDraftUnclear => new("KNOWLEDGE_008", "Bu başlıktan metin yazılamadı; konuyu biraz daha açık yazın (örn. Kargo süresi).", (int)HttpStatusCode.BadRequest);

        // ── Hazır cevaplar (bütün uygulamalar) ──
        public static AppException CannedAnswerNotFound => new("CANNED_ANSWER_001", "Hazır cevap bulunamadı; silinmiş olabilir.", (int)HttpStatusCode.NotFound);
        public static AppException CannedAnswerInvalid(string message) => new("CANNED_ANSWER_002", message, (int)HttpStatusCode.BadRequest);
        public static AppException CannedAnswerShortCodeExists(string shortCode) => new("CANNED_ANSWER_003", $"'/{shortCode}' kısayolu başka bir hazır cevapta kullanılıyor.", (int)HttpStatusCode.Conflict);
        public static AppException CannedAnswerAccessDenied => new("CANNED_ANSWER_004", "Kullanıcının şirketi bulunamadı; hazır cevaplar açılamaz.", (int)HttpStatusCode.Forbidden);

        // ── Excel (ekranlardaki "Excel'den Aktar") ──
        public static AppException ExcelInvalidRequest(string message) => new("EXCEL_001", message, (int)HttpStatusCode.BadRequest);

        // ── AiAppModel (AI uygulamalarının modeli) ──
        public static AppException AiAppModelInvalid => new("AI_026", "Seçilen model kullanılamıyor; listeden aktif bir model seçin.", (int)HttpStatusCode.BadRequest);
        public static AppException AiAppModelNotFound => new("AI_027", "Bu uygulama için kullanılabilir bir AI modeli yok. Uygulama yöneticisine başvurun.", (int)HttpStatusCode.BadRequest);
        public static AppException AiAppModelInvalidRequest(string message) => new("AI_028", message, (int)HttpStatusCode.BadRequest);

        // ── AiAppAnswerSetting (internette arama ve soru başına sınırlar) ──
        public static AppException AiAnswerSettingInvalid(string message) => new("AI_051", message, (int)HttpStatusCode.BadRequest);
        public static AppException AiChatAttachmentInvalid(string message) => new("AI_053", message, (int)HttpStatusCode.BadRequest);
        public static AppException AiChatAttachmentNotFound => new("AI_054", "Eklenen dosya bulunamadı; kaldırıp yeniden ekleyin.", (int)HttpStatusCode.BadRequest);
        public static AppException AiChatAttachmentStoreFailed => new("AI_055", "Dosya şu an yüklenemedi. Birkaç dakika sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException AiChatAttachmentMissing => new("AI_068", "Dosya bulunamadı; silinmiş olabilir.", (int)HttpStatusCode.NotFound);
        public static AppException AiAnswerSettingDenied => new("AI_052", "Bu ayarı yalnız Şirket Yöneticisi değiştirebilir.", (int)HttpStatusCode.Forbidden);

        // ── AI Sohbet'te sesli sohbet (konuşulan soru yazıya dökülür) ──
        public static AppException AiChatVoiceInvalid => new("AI_056", "Ses kaydı okunamadı; yeniden konuşun.", (int)HttpStatusCode.BadRequest);
        public static AppException AiChatVoiceTooLong(int maxSeconds) => new("AI_057", $"Kayıt çok uzun; en fazla {maxSeconds} saniye konuşun.", (int)HttpStatusCode.BadRequest);
        public static AppException AiChatVoiceUnavailable => new("AI_058", "Sesli sohbet şu an kullanılamıyor: konuşmayı yazıya dökecek yapay zekâ tanımlı değil.", (int)HttpStatusCode.ServiceUnavailable);
        public static AppException AiChatLiveVoiceUnavailable => new("AI_062", "Sesli sohbet şu an kullanılamıyor.", (int)HttpStatusCode.ServiceUnavailable);
        public static AppException AiChatLiveVoiceFailed => new("AI_063", "Sesli sohbet başlatılamadı. Birkaç saniye sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException AiChatVoiceSettingDenied => new("AI_064", "Sesli sohbet ayarlarını yalnız Şirket Yöneticisi değiştirebilir.", (int)HttpStatusCode.Forbidden);
        public static AppException AiChatVoiceSettingInvalid(string message) => new("AI_065", message, (int)HttpStatusCode.BadRequest);
        public static AppException AiChatLiveVoiceDisabled => new("AI_066", "Sesli sohbet firmanızda kapalı. AI Sohbet Ayarları → Sesli Sohbet bölümünden açılabilir.", (int)HttpStatusCode.Forbidden);
        public static AppException AiChatDictationDisabled => new("AI_067", "Sesle yazma firmanızda kapalı. AI Sohbet Ayarları → Sesli Sohbet bölümünden açılabilir.", (int)HttpStatusCode.Forbidden);

        // ── AI Sohbet listesinin Excel'e aktarılması ──
        public static AppException AiChatExportNotFound => new("AI_029", "Bu yanıtta Excel'e aktarılacak bir liste yok.", (int)HttpStatusCode.NotFound);
        public static AppException AiChatExportToolUnavailable => new("AI_030", "Bu listeye artık erişilemiyor: eklenti kapatılmış ya da izni kaldırılmış.", (int)HttpStatusCode.BadRequest);
        public static AppException AiChatExportFailed => new("AI_031", "Liste şu an alınamadı. Birkaç dakika sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException AiChatExportEmpty => new("AI_032", "Listede artık kayıt yok; Excel hazırlanmadı.", (int)HttpStatusCode.BadRequest);

        // ── AI Sohbet özel raporları ──
        public static AppException AiReportNotFound => new("AI_033", "Rapor bulunamadı; silinmiş ya da paylaşımı kapatılmış olabilir.", (int)HttpStatusCode.NotFound);
        public static AppException AiReportSourceNotFound => new("AI_034", "Bu yanıtta kaydedilecek bir rapor ya da liste yok.", (int)HttpStatusCode.NotFound);
        public static AppException AiReportInvalidRequest(string message) => new("AI_035", message, (int)HttpStatusCode.BadRequest);
        public static AppException AiReportEmpty => new("AI_036", "Bu dönemde raporda kayıt yok.", (int)HttpStatusCode.BadRequest);
        public static AppException AiReportExternalRecipients(string addresses) => new("AI_037", $"Şirketinizin kullanıcısı olmayan adresler var: {addresses}. Göndermek için onaylayın.", (int)HttpStatusCode.BadRequest);
        // Sınır AI Sohbet'ten giden bütün mailleri sayar: rapor, cevap maili, AI'ya yazdırılan mail.
        public static AppException AiReportMailLimitReached(int limit) => new("AI_038", $"Şirketinizin AI Sohbet'ten günlük mail sınırına ({limit}) ulaşıldı. Yarın yeniden deneyin.", (int)HttpStatusCode.TooManyRequests);
        public static AppException AiReportMailFailed => new("AI_039", "Rapor maili gönderilemedi. Adresleri denetleyip birkaç dakika sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);

        // ── AI Sohbet'ten mail (cevabın altındaki "Mail ile gönder" ve sohbette AI'ya yazdırılan mail) ──
        public static AppException AiChatMailAnswerNotFound => new("AI_059", "Bu cevap bulunamadı ya da gönderilecek bir metni yok.", (int)HttpStatusCode.NotFound);
        public static AppException AiChatMailInvalid(string message) => new("AI_060", message, (int)HttpStatusCode.BadRequest);
        public static AppException AiChatMailFailed => new("AI_061", "Mail gönderilemedi. Adresleri denetleyip birkaç dakika sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);

        // ── Şirkete özel OpenAI anahtarı ──
        public static AppException OpenAiAdminKeyMissing => new("AI_040", "Sunucuda OpenAI yönetici anahtarı tanımlı değil; şirkete özel anahtar açılamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException OpenAiAdminRequestFailed(string message) => new("AI_041", message, (int)HttpStatusCode.BadGateway);
        public static AppException CompanyAiKeyNotFound => new("AI_042", "Bu şirketin kendi OpenAI anahtarı yok.", (int)HttpStatusCode.NotFound);
        public static AppException CompanyAiKeyAlreadyExists => new("AI_043", "Bu şirketin zaten kendi OpenAI anahtarı var. Değiştirmek için anahtarı yenileyin.", (int)HttpStatusCode.Conflict);
        public static AppException CompanyAiKeyInvalidLimit => new("AI_044", "Aylık limit 1 ile 100.000 dolar arasında, en fazla iki ondalıklı olmalı.", (int)HttpStatusCode.BadRequest);

        // ── Şirketin Claude çalışma alanı ──
        public static AppException AnthropicAdminKeyMissing => new("AI_046", "Sunucuda Claude kuruluş anahtarı tanımlı değil; şirkete özel çalışma alanı açılamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException AnthropicAdminRequestFailed(string message) => new("AI_047", message, (int)HttpStatusCode.BadGateway);
        public static AppException CompanyClaudeWorkspaceNotFound => new("AI_048", "Bu şirketin Claude'da kendi çalışma alanı yok.", (int)HttpStatusCode.NotFound);
        public static AppException CompanyClaudeWorkspaceAlreadyExists => new("AI_049", "Bu şirketin Claude'da zaten kendi çalışma alanı var.", (int)HttpStatusCode.Conflict);
        public static AppException CompanyClaudeWorkspaceRejected => new("AI_050", "Claude bu çalışma alanı adına isteği kabul etmiyor. Alanın Claude panelinde arşivlenmediğini ve sunucudaki anahtarın bütün kuruluşa açık olduğunu denetleyin.", (int)HttpStatusCode.BadGateway);

        // ── AI sohbetinin bağlandığı müşteri kaydı (Sohbetler ekranındaki AI paneli) ──
        public static AppException AiChatSourceNotFound => new("AI_045", "AI'ya sorulacak müşteri sohbeti bulunamadı; silinmiş olabilir.", (int)HttpStatusCode.NotFound);

        // ── AiRequestLog ──
        public static AppException AiRequestLogNotFound => new("AI_011", "AI istek logu bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Nvidia ──
        public static AppException NvidiaApiKeyMissing => new("AI_012", "NVIDIA API anahtarı tanımlı değil.", (int)HttpStatusCode.InternalServerError);
        public static AppException NvidiaRequestFailed => new("AI_013", "NVIDIA API isteği başarısız oldu.", (int)HttpStatusCode.BadGateway);
        public static AppException NvidiaProviderNotFound => new("AI_014", "Aktif NVIDIA sağlayıcısı (AiProviders) bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Customer ──
        public static AppException CustomerNotFound => new("CUSTOMER_001", "Müşteri bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── CustomerType ──
        public static AppException CustomerTypeNotFound => new("CUSTOMER_TYPE_001", "Müşteri türü bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── ContactType ──
        public static AppException ContactTypeNotFound => new("CONTACT_TYPE_001", "İletişim türü bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── AddressType ──
        public static AppException AddressTypeNotFound => new("ADDRESS_TYPE_001", "Adres türü bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── CustomerDescription ──
        public static AppException CustomerDescriptionNotFound => new("CUSTOMER_DESC_001", "Müşteri açıklaması bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── CustomerAddress ──
        public static AppException CustomerAddressNotFound => new("CUSTOMER_ADDR_001", "Müşteri adresi bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── CustomerContact ──
        public static AppException CustomerContactNotFound => new("CUSTOMER_CONTACT_001", "Müşteri iletişim bilgisi bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Tag ──
        public static AppException TagNotFound => new("TAG_001", "Etiket bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Note ──
        public static AppException NoteNotFound => new("NOTE_001", "Not bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── ConversationTag ──
        public static AppException ConversationTagNotFound => new("CONV_TAG_001", "Konuşma etiketi bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── ConversationNote ──
        public static AppException ConversationNoteNotFound => new("CONV_NOTE_001", "Konuşma notu bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Product ──
        public static AppException ProductNotFound => new("PRODUCT_001", "Ürün bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ProductSearchCriteriaRequired => new("PRODUCT_002", "Ürün araması için en az bir kriter (ItemCode, Barcode veya Name) gereklidir.", (int)HttpStatusCode.BadRequest);

        // ── Conversation ──
        public static AppException ConversationNotFound => new("CONVERSATION_001", "Konuşma bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ConversationTitleTooLong(int maxLength) => new("CONVERSATION_002", $"Sohbetin adı en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);

        // ── ConversationSection ──
        public static AppException ConversationSectionNotFound => new("CONVERSATION_SECTION_001", "Bölüm bulunamadı; silinmiş olabilir.", (int)HttpStatusCode.NotFound);
        public static AppException ConversationSectionInvalid(string message) => new("CONVERSATION_SECTION_002", message, (int)HttpStatusCode.BadRequest);
        public static AppException ConversationSectionNameExists => new("CONVERSATION_SECTION_003", "Bu adda bir bölümünüz zaten var.", (int)HttpStatusCode.Conflict);

        // ── ConversationType ──
        public static AppException ConversationTypeNotFound => new("CONVERSATION_TYPE_001", "Konuşma türü bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── CompanySetting ──
        public static AppException CompanySettingDefinitionNotFound(string key) => new("COMPANY_SETTING_001", $"'{key}' şirket ayarı tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException CompanySettingDefinitionAlreadyExists(string key) => new("COMPANY_SETTING_002", $"'{key}' şirket ayarı tanımı zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException CompanySettingValueInvalid(string key, string detail) => new("COMPANY_SETTING_003", $"'{key}' ayarının değeri geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException CompanySettingCategoryNotFound => new("COMPANY_SETTING_004", "Şirket ayar kategorisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException CompanySettingCategoryCodeAlreadyExists => new("COMPANY_SETTING_005", "Bu şirket ayar kategorisi kodu zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException CompanySettingCategoryHasDefinitions => new("COMPANY_SETTING_006", "Kategoriye bağlı ayar tanımları olduğu için silinemez.", (int)HttpStatusCode.Conflict);
        public static AppException CompanySettingCategoryCodeRequired => new("COMPANY_SETTING_007", "Şirket ayar kategorisi kodu zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException CompanySettingKeyRequired => new("COMPANY_SETTING_008", "Şirket ayarı anahtarı zorunludur.", (int)HttpStatusCode.BadRequest);

        // ── Extension ──
        public static AppException ExtensionDefinitionNotFound => new("EXTENSION_001", "Extension tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionDefinitionCodeAlreadyExists => new("EXTENSION_002", "Bu extension kodu zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException CompanyExtensionNotFound => new("EXTENSION_003", "Şirket extension kaydı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException CompanyExtensionAlreadyExists => new("EXTENSION_004", "Bu şirket için extension kaydı zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException CompanyExtensionSettingNotFound => new("EXTENSION_005", "Şirket extension ayarı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException CompanyExtensionSettingAlreadyExists => new("EXTENSION_006", "Bu key için extension ayarı zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionSettingDefinitionNotFound => new("EXTENSION_007", "Extension ayar alanı tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionSettingDefinitionKeyAlreadyExists => new("EXTENSION_008", "Bu extension için setting key zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionFunctionToolNotFound => new("EXTENSION_009", "Extension function tool tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionFunctionToolNameAlreadyExists => new("EXTENSION_010", "Bu extension için tool adı zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionFunctionToolNameRequired => new("EXTENSION_011", "Tool adı zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionFunctionToolNameInvalid => new("EXTENSION_012", "Tool adı yalnızca harf, rakam, alt çizgi ve tire içerebilir (en fazla 64 karakter).", (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionFunctionToolInvalidJson => new("EXTENSION_013", "ParametersJson veya SchemaJson geçerli bir JSON değil.", (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionRequestLogNotFound => new("EXTENSION_014", "Extension istek logu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionCategoryNotFound => new("EXTENSION_015", "Extension kategorisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionCategoryCodeAlreadyExists => new("EXTENSION_016", "Bu kategori kodu zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionCategoryHasExtensions => new("EXTENSION_017", "Kategoriye bağlı extension tanımları olduğu için silinemez.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionSettingCategoryNotFound => new("EXTENSION_018", "Extension ayar kategorisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionSettingCategoryCodeAlreadyExists => new("EXTENSION_019", "Bu ayar kategorisi kodu zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionSettingCategoryHasDefinitions => new("EXTENSION_020", "Kategoriye bağlı ayar alanları olduğu için silinemez.", (int)HttpStatusCode.Conflict);
        public static AppException BackgroundJobExtensionSettingNotFound => new("EXTENSION_021", "İş parametresi ile extension ayarı arasındaki bağ bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException BackgroundJobExtensionSettingAlreadyExists => new("EXTENSION_022", "Bu extension ayarı bu iş parametresine zaten bağlı.", (int)HttpStatusCode.Conflict);
        public static AppException BackgroundJobExtensionSettingDuplicateExtension => new("EXTENSION_023", "İş parametresi aynı extension'da yalnızca bir ayara bağlanabilir.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionChatFeatureNotFound => new("EXTENSION_024", "AI Sohbet özelliği bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionChatFeatureTitleAlreadyExists => new("EXTENSION_025", "Bu eklentide aynı adla bir özellik zaten var.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionChatFeatureInvalidRequest(string message) => new("EXTENSION_026", message, (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionTypeNotFound => new("EXTENSION_027", "Eklenti tipi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionTypeCodeAlreadyExists => new("EXTENSION_028", "Bu tip kodu zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionTypeHasExtensions => new("EXTENSION_029", "Tipe bağlı eklentiler olduğu için silinemez.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionTypeInvalidRequest(string message) => new("EXTENSION_030", message, (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionConnectionTestNotSupported => new("EXTENSION_031", "Bu eklenti için bağlantı testi yok.", (int)HttpStatusCode.BadRequest);
        public static AppException CompanyExtensionDisabled => new("EXTENSION_032", "Eklenti şirkette kapalı; test etmeden önce açın.", (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionWebhookNotFound => new("EXTENSION_033", "Bildirim adresi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ExtensionWebhookUnauthorized => new("EXTENSION_034", "Bildirim adresinin anahtarı, kullanıcı adı ya da şifresi hatalı.", (int)HttpStatusCode.Unauthorized);
        public static AppException ExtensionWebhookNotSupported => new("EXTENSION_035", "Bu eklenti bildirim (webhook) gönderemiyor.", (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionToolClosed => new("EXTENSION_036", "Bu araç henüz kullanıma açılmadı; şirket için açılamaz.", (int)HttpStatusCode.Conflict);
        public static AppException ExtensionWebhookSubscribeFailed(string siteName, string detail) => new("EXTENSION_037", $"{siteName} bildirimleri (webhook) siteye kaydedilemedi: {detail}", (int)HttpStatusCode.BadGateway);

        // ── Notification ──
        public static AppException NotificationNotFound => new("NOTIFICATION_001", "Bildirim bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Segment ──
        public static AppException SegmentNotFound => new("SEGMENT_001", "Segment bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException SegmentAlreadyExists => new("SEGMENT_002", "Bu isimde bir segment zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException ConversationSegmentNotFound => new("SEGMENT_003", "Konuşma-Segment ilişkisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ConversationSegmentAlreadyExists => new("SEGMENT_004", "Konuşma zaten bu segmentte.", (int)HttpStatusCode.Conflict);

        // ── ConversationListDescription ──
        public static AppException ConversationListDescriptionNotFound => new("LIST_DESC_001", "Liste tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ConversationListDescriptionAlreadyExists => new("LIST_DESC_002", "Bu isimde bir liste zaten mevcut.", (int)HttpStatusCode.Conflict);

        // ── ConversationList ──
        public static AppException ConversationListNotFound => new("CONV_LIST_001", "Konuşma-Liste ilişkisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ConversationListAlreadyExists => new("CONV_LIST_002", "Konuşma zaten bu listede.", (int)HttpStatusCode.Conflict);

        // ── Shortcut ──
        public static AppException ShortcutTypeNotFound => new("SHORTCUT_001", "Kısayol tipi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ShortcutNotFound => new("SHORTCUT_002", "Kısayol bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ShortcutShortCodeAlreadyExists => new("SHORTCUT_003", "Bu kısa kod zaten kullanılıyor.", (int)HttpStatusCode.Conflict);
        public static AppException ShortcutTypeNameAlreadyExists => new("SHORTCUT_004", "Bu isimde bir kısayol tipi zaten mevcut.", (int)HttpStatusCode.Conflict);

        // ── UserType ──
        public static AppException UserTypeNotFound => new("USERTYPE_001", "Kullanıcı tipi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException UserTypeCodeAlreadyExists => new("USERTYPE_002", "Bu kodda bir kullanıcı tipi zaten mevcut.", (int)HttpStatusCode.Conflict);
        public static AppException UserTypeNameAlreadyExists => new("USERTYPE_003", "Bu isimde bir kullanıcı tipi zaten mevcut.", (int)HttpStatusCode.Conflict);

        // ── IntegrationCustomer ──
        public static AppException IntegrationCustomerNotFound => new("INTEGRATION_CUSTOMER_001", "Entegrasyon müşteri ilişkisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException IntegrationCustomerAlreadyExists => new("INTEGRATION_CUSTOMER_002", "Bu entegrasyon kullanıcısı ile müşteri ilişkisi zaten mevcut.", (int)HttpStatusCode.Conflict);

        // ── Plan ──
        public static AppException PlanNotFound => new("PLAN_001", "Plan bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException NoActiveSubscription => new("PLAN_002", "Şirketin aktif bir aboneliği bulunamadı.", (int)HttpStatusCode.Forbidden);
        public static AppException MaxUserCountExceeded => new("PLAN_003", "Plana tanımlı maksimum kullanıcı sayısına ulaşıldı.", (int)HttpStatusCode.Forbidden);
        public static AppException MaxMessageCountExceeded => new("PLAN_004", "Plana tanımlı maksimum mesaj sayısına ulaşıldı.", (int)HttpStatusCode.Forbidden);
        public static AppException MaxConnectedWebsitesExceeded => new("PLAN_005", "Plana tanımlı maksimum bağlı web sitesi sayısına ulaşıldı.", (int)HttpStatusCode.Forbidden);
        public static AppException MaxConnectedSocialMediaAccountCountExceeded => new("PLAN_006", "Plana tanımlı maksimum sosyal medya hesabı sayısına ulaşıldı.", (int)HttpStatusCode.Forbidden);
        public static AppException SubscriptionExpired => new("PLAN_007", "Abonelik süresi dolmuş.", (int)HttpStatusCode.Forbidden);

        public static AppException PlanInvalid => new("PLAN_008", "Lisans adı zorunludur; fiyat ve limitler negatif olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException PlanInUse => new("PLAN_009", "Bu lisansı kullanan abonelik ya da ödeme var; silmek yerine pasif yapın.", (int)HttpStatusCode.Conflict);
        public static AppException PlanNotPurchasable => new("PLAN_010", "Bu lisans kartla satın alınamaz; bizimle iletişime geçin.", (int)HttpStatusCode.BadRequest);
        public static AppException AppNotInPlan => new("PLAN_011", "Bu uygulamanın lisansı yok ya da süresi doldu. Abonelik ve Kredi ekranından lisans alabilirsiniz.", (int)HttpStatusCode.Forbidden);

        public static AppException SubscriptionEnded => new("PLAN_012", "E-Ticaret SMS lisansınızın süresi dolduğu için SMS gönderimi durdu. Abonelik ve Kredi ekranından yenileyince yeniden başlar.", (int)HttpStatusCode.PaymentRequired);
        public static AppException PlanAppsRequired => new("PLAN_013", "Lisansın açtığı en az bir uygulama seçin.", (int)HttpStatusCode.BadRequest);
        public static AppException LicenceRequired => new("PLAN_014", "Alınacak en az bir lisans seçin.", (int)HttpStatusCode.BadRequest);
        public static AppException LicenceAlreadyCovered(string licenceName, string coveringName) => new("PLAN_015", $"{licenceName} zaten {coveringName} lisansının içinde; ayrıca almanız gerekmez.", (int)HttpStatusCode.Conflict);
        public static AppException AiLicenceRequired => new("PLAN_017", "AI kredisi yüklemek için yapay zekâ kullanan bir uygulamanın lisansı gerekir.", (int)HttpStatusCode.Forbidden);
        public static AppException LicenceCurrencyMismatch => new("PLAN_016", "Farklı para birimindeki lisanslar birlikte alınamaz; ayrı ayrı alın.", (int)HttpStatusCode.BadRequest);

        public static AppException ProductCodeInvalid => new("PLAN_018", "Ürün kodu 2 - 40 karakter olmalı; yalnız İngilizce harf, rakam ve tire kullanın (örn. LIS-SMS).", (int)HttpStatusCode.BadRequest);
        public static AppException ProductCodeInUse(string code, string productName) => new("PLAN_019", $"{code} kodu {productName} ürününde kullanılıyor; başka bir kod yazın.", (int)HttpStatusCode.Conflict);

        // ── AiCredit (AI kredisi) ──
        public static AppException AiCreditExhausted => new("AI_CREDIT_001", "AI krediniz bitti. Abonelik ve Kredi ekranından kredi yükleyince yapay zekâ yeniden çalışır.", (int)HttpStatusCode.PaymentRequired);
        public static AppException AiCreditSettingsInvalid => new("AI_CREDIT_002", "Kredi ayarları geçersiz: oranlar ve tutarlar sıfırdan büyük, hazır tutarlar en az / en çok yükleme arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException AiCreditEntryInvalid => new("AI_CREDIT_003", "Ya alınan tutarı ya da eklenecek krediyi girin.", (int)HttpStatusCode.BadRequest);
        public static AppException AiCreditAmountInvalid(decimal min, decimal max) => new("AI_CREDIT_004", $"Yüklenecek tutar {min:0.##} - {max:0.##} dolar arasında olmalıdır.", (int)HttpStatusCode.BadRequest);

        // ── Billing (Abonelik ödemesi) ──
        public static AppException BillingPeriodInvalid => new("BILLING_001", "Ödeme dönemi aylık ya da yıllık olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException TrialEndDateRequired => new("BILLING_002", "Deneme lisansı için bitiş tarihi girin.", (int)HttpStatusCode.BadRequest);
        public static AppException PaymentAmountInvalid => new("BILLING_003", "Alınan tutar negatif olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException PaymentFormUnavailable => new("BILLING_004", "Ödeme formu açılamadı; biraz sonra tekrar deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException CardPaymentNotConfigured => new("BILLING_005", "Kartla ödeme henüz açık değil; bizimle iletişime geçin.", (int)HttpStatusCode.BadRequest);
        public static AppException BillingContactRequired => new("BILLING_006", "Ödeme için geçerli bir telefon ve açık adres girin.", (int)HttpStatusCode.BadRequest);
        public static AppException SubscriptionPurchaseDenied => new("BILLING_007", "Lisansı yalnız Şirket Yöneticisi satın alabilir.", (int)HttpStatusCode.Forbidden);
        public static AppException ExchangeRateUnavailable => new("BILLING_008", "Güncel döviz kuru okunamadı; biraz sonra tekrar deneyin.", (int)HttpStatusCode.ServiceUnavailable);
        public static AppException BillingCurrencyInvalid => new("BILLING_009", "Para birimi TRY, USD ya da EUR olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException PayTrFieldInvalid(string field, int maxLength) => new("BILLING_010", $"{field} boş olamaz ve en fazla {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);
        public static AppException PayTrRejected(string reason) => new("BILLING_011", $"PayTR bilgileri kabul etmedi, kartla ödeme açılmadı: {reason}", (int)HttpStatusCode.BadRequest);
        public static AppException PayTrUnreachable => new("BILLING_012", "PayTR'ye ulaşılamadığı için bilgiler doğrulanamadı ve kaydedilmedi; biraz sonra tekrar deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException PaymentSimulationClosed => new("BILLING_013", "Deneme ortamı kapalı ya da bu kullanıcıya açık değil.", (int)HttpStatusCode.Forbidden);
        public static AppException PaymentSimulationEmailsInvalid(string message) => new("BILLING_014", message, (int)HttpStatusCode.BadRequest);
        public static AppException PaymentSimulationLevelInvalid => new("BILLING_015", "Kredi harcama seçeneği LOW ya da ALL olmalıdır.", (int)HttpStatusCode.BadRequest);

        public static AppException CartEmpty => new("BILLING_016", "Sepetiniz boş; en az bir lisans ya da AI kredisi ekleyin.", (int)HttpStatusCode.BadRequest);
        public static AppException BankTransferNotAvailable => new("BILLING_017", "Havaleyle ödeme henüz açık değil; bizimle iletişime geçin.", (int)HttpStatusCode.BadRequest);
        public static AppException PaymentNotAwaitingApproval => new("BILLING_018", "Bu ödeme onay beklemiyor; sayfayı yenileyip yeniden bakın.", (int)HttpStatusCode.Conflict);
        public static AppException BankAccountInvalid(string message) => new("BILLING_019", message, (int)HttpStatusCode.BadRequest);

        // Hediye çeki (Lisanslar > Hediye Çekleri; sepette kod). Başka şirketin ve pasif çekin kodu da "geçerli değil" der.
        public static AppException VoucherNotValid => new("BILLING_020", "Bu hediye çeki kodu geçerli değil.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherNotStarted(System.DateTime startDate) => new("BILLING_021", $"Bu hediye çeki {startDate:dd.MM.yyyy} tarihinde geçerli olur.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherExpired => new("BILLING_022", "Bu hediye çekinin süresi doldu.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherUsedUp => new("BILLING_023", "Bu hediye çekinin kullanım hakkı doldu.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherAlreadyUsed => new("BILLING_024", "Bu hediye çekini daha önce kullandınız.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherMinAmount(string amount) => new("BILLING_025", $"Bu hediye çeki en az {amount} (KDV hariç) tutarındaki sepette geçer.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherNoLicence => new("BILLING_026", "Bu hediye çeki yalnız lisanslarda geçer; sepete lisans ekleyin.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherCoversCart => new("BILLING_027", "Hediye çeki sepetin tamamını karşılıyor; sepete ürün ekleyin ya da bizimle iletişime geçin.", (int)HttpStatusCode.BadRequest);
        public static AppException VoucherInvalid(string message) => new("BILLING_028", message, (int)HttpStatusCode.BadRequest);
        public static AppException VoucherInUse => new("BILLING_029", "Kullanılmış hediye çeki silinemez; satıştan kaldırmak için pasife alın.", (int)HttpStatusCode.Conflict);
        public static AppException VoucherNotFound => new("BILLING_030", "Hediye çeki bulunamadı; sayfayı yenileyin.", (int)HttpStatusCode.NotFound);

        // Otomatik yenileme (kayıtlı kart)
        public static AppException AutoRenewNotAvailable => new("BILLING_031", "Otomatik yenileme henüz açık değil; bizimle iletişime geçin.", (int)HttpStatusCode.BadRequest);
        public static AppException SavedCardRequired => new("BILLING_032", "Otomatik yenileme için kayıtlı kartınız yok. Lisansı kartla alırken \"Kartım kaydedilsin\" seçeneğini işaretleyin.", (int)HttpStatusCode.BadRequest);
        public static AppException AutoRenewNotPossible => new("BILLING_033", "Bu lisans otomatik yenilenemez (deneme ya da özel fiyatlı lisans).", (int)HttpStatusCode.BadRequest);
        public static AppException CardStoreNeedsLicence => new("BILLING_034", "Kart, lisans alırken kaydedilir; sepete en az bir lisans ekleyin.", (int)HttpStatusCode.BadRequest);
        public static AppException SavedCardDeleteFailed => new("BILLING_035", "Kart PayTR'den silinemedi; biraz sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException AutoRenewChangeDenied => new("BILLING_036", "Otomatik yenilemeyi ve kayıtlı kartı yalnız Şirket Yöneticisi değiştirebilir.", (int)HttpStatusCode.Forbidden);

        // ── Subscription ──
        public static AppException SubscriptionNotFound => new("SUBSCRIPTION_001", "Abonelik bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException SubscriptionAlreadyActive => new("SUBSCRIPTION_002", "Şirketin zaten aktif bir aboneliği var.", (int)HttpStatusCode.Conflict);
        public static AppException SubscriptionInactive => new("SUBSCRIPTION_003", "Mevcut abonelik aktif değil veya iptal edilmiş.", (int)HttpStatusCode.BadRequest);
        public static AppException SubscriptionStartDateRequired => new("SUBSCRIPTION_004", "Başlangıç tarihi zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException SubscriptionEndDateInvalid => new("SUBSCRIPTION_005", "Bitiş tarihi başlangıç tarihinden sonra olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException SubscriptionTotalLimitInvalid => new("SUBSCRIPTION_006", "Toplam mesaj limiti sıfırdan büyük olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException SubscriptionUsedCountInvalid => new("SUBSCRIPTION_007", "Kullanılan mesaj sayısı negatif olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException SubscriptionRemainCountInvalid => new("SUBSCRIPTION_008", "Kalan mesaj sayısı negatif olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException SubscriptionSamePlanNotAllowed => new("SUBSCRIPTION_009", "Zaten bu plana abonesiniz. Farklı bir plan seçiniz.", (int)HttpStatusCode.Conflict);
        public static AppException SubscriptionStarterPlanOnlyOnce => new("SUBSCRIPTION_010", "Starter plan bir deneme paketidir ve yalnızca bir kez abone olunabilir.", (int)HttpStatusCode.Conflict);

        // ── SubscriptionPayment ──
        public static AppException SubscriptionPaymentNotFound => new("SUBSCRIPTION_PAYMENT_001", "Abonelik ödemesi bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── SubscriptionUsage ──
        public static AppException SubscriptionUsageNotFound => new("SUBSCRIPTION_USAGE_001", "Abonelik kullanım kaydı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Neighbourhood ──
        public static AppException NeighbourhoodNotFound => new("NEIGHBOURHOOD_001", "Mahalle bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException UnsupportedFileFormat => new("NEIGHBOURHOOD_002", "Desteklenmeyen dosya formatı. Lütfen CSV veya TSV (metin tabanlı) dosya yükleyin. Excel (.xls/.xlsx) dosyaları desteklenmemektedir.", (int)HttpStatusCode.BadRequest);

        // ── RegisterInvitation ──
        public static AppException RegisterInvitationNotFound => new("REG_INV_001", "Kayıt daveti bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException RegisterInvitationExpired => new("REG_INV_002", "Kayıt davetinin süresi dolmuş.", (int)HttpStatusCode.BadRequest);
        public static AppException RegisterInvitationAlreadyUsed => new("REG_INV_003", "Bu kayıt daveti zaten kullanılmış.", (int)HttpStatusCode.BadRequest);
        public static AppException RegisterInvitationTokenInvalid => new("REG_INV_004", "Geçersiz kayıt davet tokeni.", (int)HttpStatusCode.BadRequest);
        public static AppException RegisterInvitationEmailAlreadyExists => new("REG_INV_005", "Bu e-posta adresi sistemde zaten kayıtlı.", (int)HttpStatusCode.Conflict);

        // ── Ticimax ──
        public static AppException TicimaxConnectionNotFound => new("TICIMAX_001", "Ticimax bağlantı bilgileri bulunamadı (Web_Servis_Kodu veya Alan_Adı eksik).", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxOrderNotFound => new("TICIMAX_002", "Sipariş bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException TicimaxCustomerNotRegistered => new("TICIMAX_003", "Müşteri Ticimax'a kayıtlı değil. Önce müşteriyi kaydedin.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxCustomerAddressMissing => new("TICIMAX_004", "Müşterinin Ticimax'ta kayıtlı adresi bulunamadı. Önce müşteri adresini kaydedin.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxInvalidCustomerId => new("TICIMAX_005", "Geçersiz Ticimax müşteri ID'si.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxInvalidAddressId => new("TICIMAX_006", "Geçersiz Ticimax adres ID'si.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxOrderIdOrNoRequired => new("TICIMAX_007", "Sipariş ID'si veya sipariş numarası zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxOrderNotFoundInApi => new("TICIMAX_008", "Ticimax'ta sipariş bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException TicimaxInvalidDateRange => new("TICIMAX_009", "startDate, endDate değerinden büyük olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxInvalidOrderStatus(string? status) => new("TICIMAX_010", $"Geçersiz sipariş durumu: {status}.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxGiftVoucherCodeRequired => new("TICIMAX_011", "Hediye çeki kodu zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxDateRangeRequired => new("TICIMAX_012", "startDate ve endDate zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxProductNotFound => new("TICIMAX_013", "Ticimax'ta ürün bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException TicimaxStockItemsRequired => new("TICIMAX_014", "Güncellenecek en az bir ürün (barkod ya da ürün kodu ve yeni stok adedi) zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxTooManyStockItems(int max) => new("TICIMAX_015", $"Tek seferde en fazla {max} ürünün stoğu güncellenebilir.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxInvalidStockQuantity(string? key) => new("TICIMAX_016", $"Geçersiz stok adedi ({key}): 0 ya da daha büyük bir sayı olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxVariantNotResolved(string key, int matchCount) => new("TICIMAX_017", matchCount == 0 ? $"'{key}' ile eşleşen ürün varyasyonu bulunamadı." : $"'{key}' birden çok varyasyonla eşleşti ({matchCount}); barkod ile belirtin.", (int)HttpStatusCode.BadRequest);
        public static AppException TicimaxPreviousOrderStatusNotFound => new("TICIMAX_018", "Siparişin iade talebinden önceki durumu Ticimax'ta bulunamadı; sipariş durumu değiştirilmedi.", (int)HttpStatusCode.NotFound);
        public static AppException TicimaxOrderMemberMissing => new("TICIMAX_019", "Siparişin Ticimax'ta bağlı olduğu üye bulunamadı; bu işlemi sitenin kendi panelinden yapın.", (int)HttpStatusCode.Conflict);
        public static AppException TicimaxExchangeVariantUnavailable(string? productName) => new("TICIMAX_020", $"Değişim için seçilen {(string.IsNullOrWhiteSpace(productName) ? "ürün" : $"\"{productName}\" seçeneği")} artık sitede satışta değil ya da stoğu yetmiyor.", (int)HttpStatusCode.Conflict);
        public static AppException TicimaxExchangeOrderRejected(string? reason) => new("TICIMAX_021", string.IsNullOrWhiteSpace(reason) ? "Ticimax değişim siparişini açmadı ve sebep bildirmedi. Sitede yeni sipariş olup olmadığını kontrol edin." : $"Ticimax değişim siparişini açmadı: {reason}", (int)HttpStatusCode.BadGateway);
        public static AppException TicimaxGiftVoucherNotVerified(IReadOnlyCollection<string> codes) => new("TICIMAX_022", $"Hediye çeki sitede istenen indirimle açılamadı, müşteriye kod gönderilmedi. Çeki Ticimax panelinden elle açabilirsiniz.{(codes.Count > 0 ? $" Panelde şu kodlu çekleri silin: {string.Join(", ", codes)}" : string.Empty)}", (int)HttpStatusCode.BadGateway);
        public static AppException TicimaxTooManyRequests => new("TICIMAX_023", "Ticimax kısa sürede çok fazla istek aldığı için şu an cevap vermiyor; birkaç dakika sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);

        /// <summary>
        /// Ticimax API'den dönen dinamik hata mesajları için factory method.
        /// </summary>
        public static AppException TicimaxApiError(string? detail = null) =>
            new("TICIMAX_API", detail ?? "Ticimax API hatası.", (int)HttpStatusCode.BadGateway);

        // ── İkas ──
        public static AppException IkasUpdateItemsRequired => new("IKAS_001", "Güncellenecek en az bir kayıt gönderilmelidir.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasProductVariantIdRequired => new("IKAS_002", "Her kayıt için productId ve variantId zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasStockLocationIdRequired => new("IKAS_003", "Her stok kaydı için stockLocationId zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasNegativeValueNotAllowed => new("IKAS_004", "Stok ve fiyat değerleri negatif olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasStockFilterRequired => new("IKAS_005", "Stok sorgusu için barkod/ürün kodu veya kritik stok eşiği (maxStockCount) zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasInvalidDateRange => new("IKAS_006", "startDate, endDate değerinden büyük olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasProductCodesRequired => new("IKAS_007", "En az bir ürün kodu veya barkod gönderilmelidir.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasTooManyProductCodes(int maxCount) => new("IKAS_008", $"Tek istekte en fazla {maxCount} ürün kodu veya barkod sorgulanabilir.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasProductDateRangeRequired => new("IKAS_009", "Tarih bazlı ürün sorgusu için startDate veya endDate zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasProductDateScanLimitExceeded(int maxCount) => new("IKAS_010", $"Tarih aralığı taranırken {maxCount} ürün sınırına ulaşıldı; aralığı daraltın.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasTooManyUpdateItems(int maxCount) => new("IKAS_011", $"Tek seferde en fazla {maxCount} ürün güncellenebilir.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasUpdateCodeRequired => new("IKAS_012", "Her kayıt için barkod ya da ürün kodu (code) zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasUpdateValueRequired(string code) => new("IKAS_013", $"'{code}' için yeni değer gönderilmedi.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasVariantNotResolved(string code, int matchCount) => new("IKAS_014", matchCount == 0 ? $"'{code}' ile eşleşen ürün varyantı bulunamadı." : $"'{code}' birden çok varyantla eşleşti ({matchCount}); varyantın kendi barkodunu kullanın.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasStockLocationNotResolved(string locationNames) => new("IKAS_015", $"Depo belirlenemedi; stockLocationId gönderin. Depolar: {locationNames}.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasInvalidDiscountPrice(string code) => new("IKAS_016", $"'{code}' için indirimli fiyat satış fiyatından küçük olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasOrderNumberRequired => new("IKAS_017", "Sipariş numarası zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasOrderNotFound(string orderNumber) => new("IKAS_018", $"İkas'ta {orderNumber} numaralı sipariş bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException IkasOrderNotShippable(string orderNumber, string status) => new("IKAS_019", $"{orderNumber} numaralı siparişin durumu ({status}) gönderime uygun değil.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasNothingToFulfill(string orderNumber) => new("IKAS_020", $"{orderNumber} numaralı siparişte gönderilmeyi bekleyen ürün yok; paket zaten oluşturulmuşsa paket durumunu güncelleyin.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasInvalidPackageStatus(string? status, string allowed) => new("IKAS_021", $"Geçersiz paket durumu: {status}. Kullanılabilecek durumlar: {allowed}.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasPackageNotResolved(string packageNumbers) => new("IKAS_022", $"Paket belirlenemedi; packageNumber gönderin. Siparişteki paketler: {packageNumbers}.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasSummaryDateRangeRequired => new("IKAS_023", "startDate ve endDate zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasStorefrontChannelNotFound => new("IKAS_024", "İkas mağazasında web sitesi satış kanalı bulunamadı.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasSiteProductsUnreadable => new("IKAS_025", "İkas ürünleri okunamadı; biraz sonra yeniden deneyin.", (int)HttpStatusCode.BadGateway);
        public static AppException IkasMcpTokenMissing => new("IKAS_026", "İkas MCP anahtarı girilmemiş. Eklenti Ayarları'nda İkas'ın MCP Anahtarı alanını doldurun.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasMcpOperationNameRequired => new("IKAS_027", "İşlemin adı zorunludur; sorguya ad verin (ör. query siparisler { … }).", (int)HttpStatusCode.BadRequest);
        public static AppException IkasMcpQueryOnly => new("IKAS_028", "Bu araç yalnız okur; mağazada kayıt değiştiren işlem burada çalıştırılamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasMcpChangeRequired => new("IKAS_029", "Değişiklik için adı olan bir mutation gönderilmelidir.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasMcpInvalidDate(string value) => new("IKAS_030", $"Tarih okunamadı: {value}. Biçim: date:2026-12-14 ya da date:2026-12-14 16:30.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasMcpInvalidVariables => new("IKAS_031", "variables geçerli bir JSON nesnesi olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasMcpResultTooLong(int length, int maxLength) => new("IKAS_032", $"Sonuç çok uzun ({length} karakter, en fazla {maxLength}); daha az alan isteyin ya da sayfadaki kayıt sayısını (limit) düşürün.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasMcpStoreMismatch => new("IKAS_033", "MCP anahtarı başka bir İkas mağazasına ait. Anahtarı bu mağazanın panelinden alın ya da alanı boş bırakın.", (int)HttpStatusCode.BadRequest);
        public static AppException IkasOrderRangeRequired => new("IKAS_034", "Sipariş listesi için tarih aralığı zorunludur (uzunluğu serbest): orderedAt filtresini variables'ta başlangıç (gte) ve bitişle (lte) verin, ör. {\"tarih\":{\"gte\":\"date:2026-12-01\",\"lte\":\"date:2026-12-14 23:59\"}}.", (int)HttpStatusCode.BadRequest);

        // ── Shopify ──
        /// <summary>
        /// Shopify isteklerinde parametre doğrulama hataları için factory method.
        /// </summary>
        public static AppException ShopifyInvalidRequest(string detail) =>
            new("SHOPIFY_001", detail, (int)HttpStatusCode.BadRequest);

        // ── Arka plan işleri ──
        public static AppException BackgroundJobNotFound(string code) => new("BGJOB_001", $"'{code}' arka plan işi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException BackgroundJobSettingNotFound(string code, string settingKey) => new("BGJOB_002", $"'{code}' işinde '{settingKey}' parametre tanımı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException BackgroundJobDisabled(string code) => new("BGJOB_003", $"'{code}' arka plan işi kapalı; önce açılmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException BackgroundJobInvalidRequest(string detail) => new("BGJOB_004", $"Arka plan işi isteği geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException BackgroundJobSettingValueInvalid(string settingKey, string detail) => new("BGJOB_005", $"'{settingKey}' parametresinin değeri geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException BackgroundJobSettingAlreadyExists(string code, string settingKey) => new("BGJOB_006", $"'{code}' işinde '{settingKey}' parametre tanımı zaten var.", (int)HttpStatusCode.Conflict);

        // ── Pazaryeri soruları ──
        public static AppException MarketplaceQuestionNotFound => new("MPQUESTION_001", "Pazaryeri sorusu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException MarketplaceQuestionSyncStateNotFound => new("MPQUESTION_002", "Pazaryeri soru senkron durumu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException MarketplaceQuestionProviderNotSupported(string provider) => new("MPQUESTION_003", $"'{provider}' için soru senkronu desteklenmiyor.", (int)HttpStatusCode.BadRequest);
        public static AppException MarketplaceQuestionExtensionNotEnabled(string provider) => new("MPQUESTION_004", $"'{provider}' extension'ı şirket için aktif değil veya tanımlı değil.", (int)HttpStatusCode.BadRequest);
        public static AppException MarketplaceQuestionInvalidRequest(string detail) => new("MPQUESTION_005", $"Pazaryeri soru isteği geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException MarketplaceQuestionAccessDenied => new("MPQUESTION_006", "Bu soruya erişim yetkiniz bulunmamaktadır.", (int)HttpStatusCode.Forbidden);
        public static AppException MarketplaceQuestionNotAnswerable(string detail) => new("MPQUESTION_007", $"Soru cevaplanamaz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException MarketplaceQuestionAnswerFailed(string detail) => new("MPQUESTION_008", $"Cevap pazaryerine gönderilemedi: {detail}", (int)HttpStatusCode.BadGateway);
        public static AppException MarketplaceQuestionAiDraftFailed(string detail) => new("MPQUESTION_009", $"AI cevap taslağı oluşturulamadı: {detail}", (int)HttpStatusCode.BadGateway);
        public static AppException MarketplaceQuestionAiModelNotFound(string detail) => new("MPQUESTION_010", $"Soru-cevap için AI modeli bulunamadı: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException MarketplaceQuestionKnowledgeNotFound => new("MPQUESTION_011", "Bilgi kaynağı bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException MarketplaceQuestionAlreadyAnswered(bool isRefreshed) => new("MPQUESTION_013",
            "Bu soru pazaryerinde daha önce cevaplanmış; cevabınız gönderilmedi. " + (isRefreshed
                ? "Soru pazaryerinden yeniden okundu."
                : "Soru Cevaplandı yapıldı, pazaryerindeki cevap şu an okunamadı."), (int)HttpStatusCode.Conflict);
        public static AppException MarketplaceQuestionKnowledgeGenerateFailed(string detail) => new("MPQUESTION_012", $"Bilgi kaynağı önerileri oluşturulamadı: {detail}", (int)HttpStatusCode.BadGateway);

        // ── Ham GraphQL (İkas, Shopify) ──
        public static AppException ExtensionGraphQlQueryRequired => new("GRAPHQL_001", "GraphQL sorgusu (query) zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionGraphQlMutationNotAllowed => new("GRAPHQL_002", "Sorgu mağaza verisini değiştiren bir mutation/subscription içeriyor; çalıştırmak için AllowMutation=true gönderin.", (int)HttpStatusCode.BadRequest);
        public static AppException ExtensionGraphQlFailed(string provider, string detail) => new("GRAPHQL_003", $"{provider} GraphQL isteği başarısız: {detail}", (int)HttpStatusCode.BadGateway);
        public static AppException McpTokenRejected(string provider) => new("MCP_001", $"{provider} MCP anahtarı kabul edilmedi. Anahtarı panelden yeniden alıp Eklenti Ayarları'na girin.", (int)HttpStatusCode.BadGateway);
        public static AppException McpCallFailed(string provider, string detail) => new("MCP_002", $"{provider} MCP isteği başarısız: {detail}", (int)HttpStatusCode.BadGateway);

        // ── Hepsiburada ──
        public static AppException HepsiburadaStockFilterRequired => new("HEPSIBURADA_001", "barcode veya productCode alanlarından en az biri zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException HepsiburadaUpdateItemsRequired => new("HEPSIBURADA_002", "Güncellenecek en az bir satır gönderilmelidir.", (int)HttpStatusCode.BadRequest);
        public static AppException HepsiburadaUploadIdRequired => new("HEPSIBURADA_003", "uploadId zorunludur.", (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Hepsiburada isteklerinde parametre doğrulama hataları için factory method.
        /// </summary>
        public static AppException HepsiburadaInvalidRequest(string detail) =>
            new("HEPSIBURADA_004", detail, (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Hepsiburada API'den dönen dinamik hata mesajları için factory method.
        /// </summary>
        public static AppException HepsiburadaApiError(string? detail = null) =>
            new("HEPSIBURADA_API", detail ?? "Hepsiburada API hatası.", (int)HttpStatusCode.BadGateway);

        // ── Beymen ──
        /// <summary>
        /// Beymen isteklerinde parametre doğrulama hataları için factory method.
        /// </summary>
        public static AppException BeymenInvalidRequest(string detail) =>
            new("BEYMEN_001", detail, (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Beymen API'den dönen dinamik hata mesajları için factory method.
        /// </summary>
        public static AppException BeymenApiError(string? detail = null) =>
            new("BEYMEN_API", detail ?? "Beymen API hatası.", (int)HttpStatusCode.BadGateway);

        // ── Çiçeksepeti ──
        /// <summary>
        /// Çiçeksepeti isteklerinde parametre doğrulama hataları için factory method.
        /// </summary>
        public static AppException CicekSepetiInvalidRequest(string detail) =>
            new("CICEKSEPETI_001", detail, (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Çiçeksepeti API'den dönen dinamik hata mesajları için factory method.
        /// </summary>
        public static AppException CicekSepetiApiError(string? detail = null) =>
            new("CICEKSEPETI_API", detail ?? "Çiçeksepeti API hatası.", (int)HttpStatusCode.BadGateway);

        // ── n11 ──
        /// <summary>
        /// n11 isteklerinde parametre doğrulama hataları için factory method.
        /// </summary>
        public static AppException N11InvalidRequest(string detail) =>
            new("N11_001", detail, (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// n11 REST/SOAP servislerinden dönen hata mesajları için factory method.
        /// </summary>
        public static AppException N11ApiError(string? detail = null) =>
            new("N11_API", detail ?? "n11 API hatası.", (int)HttpStatusCode.BadGateway);

        // ── Kargo (DHL, Aras, Yurtiçi, Sürat, Hepsijet) ──
        /// <summary>
        /// Kargo oluşturma isteğindeki eksik/hatalı alanlar için factory method.
        /// </summary>
        public static AppException CargoInvalidRequest(string detail) =>
            new("CARGO_001", detail, (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Kargo firmasının gönderiyi reddetmesi veya servise ulaşılamaması için factory method.
        /// </summary>
        public static AppException CargoCreateFailed(string providerName, string? detail = null) =>
            new("CARGO_API", $"{providerName} kargo oluşturulamadı: {detail ?? "bilinmeyen hata"}", (int)HttpStatusCode.BadGateway);

        /// <summary>
        /// Kargo firmasının iptali reddetmesi veya servise ulaşılamaması için factory method.
        /// </summary>
        public static AppException CargoCancelFailed(string providerName, string? detail = null) =>
            new("CARGO_API", $"{providerName} kargo iptal edilemedi: {detail ?? "bilinmeyen hata"}", (int)HttpStatusCode.BadGateway);

        /// <summary>
        /// Extension kodu için kargo servisi tanımlı değil (ICargoSenderService eşlemesi yok).
        /// </summary>
        public static AppException CargoProviderNotSupported(string providerCode) =>
            new("CARGO_002", $"'{providerCode}' için kargo gönderisi oluşturma desteklenmiyor.", (int)HttpStatusCode.BadRequest);

        // ── Sipariş takip (müşteriye açık ekran) ──
        public static AppException OrderTrackingExtensionNotFound => new("ORDERTRACK_001", "Sipariş takibi için extension bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException OrderTrackingProviderNotSupported(string provider) => new("ORDERTRACK_002", $"'{provider}' için sipariş takibi desteklenmiyor.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderTrackingExtensionNotEnabled(string provider) => new("ORDERTRACK_003", $"'{provider}' extension'ı şirket için aktif değil.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderTrackingOrderNotFound => new("ORDERTRACK_004", "Sipariş bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException OrderTrackingOrderNumberRequired => new("ORDERTRACK_005", "Sipariş numarası zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderTrackingPhoneNotFound => new("ORDERTRACK_006", "Siparişte doğrulama kodu gönderilecek telefon numarası yok.", (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Doğrulama kodu SMS'i gönderilemediğinde; kod üretilmiş ama aktif edilmemiştir.
        /// </summary>
        public static AppException OrderTrackingSmsFailed(string? detail = null) =>
            new("ORDERTRACK_007", $"Doğrulama kodu gönderilemedi: {detail ?? "bilinmeyen hata"}", (int)HttpStatusCode.BadGateway);

        // ── Sipariş bağlantısı (müşteriye SMS doğrulamasız gönderilen link) ──
        /// <summary>Bağlantı yok, şirkete ait değil ya da personel tarafından kapatılmış.</summary>
        public static AppException OrderTrackingLinkNotFound => new("ORDERTRACK_008", "Sipariş bağlantısı geçersiz ya da kullanıma kapatılmış.", (int)HttpStatusCode.NotFound);
        public static AppException OrderTrackingLinkExpired => new("ORDERTRACK_009", "Sipariş bağlantısının süresi dolmuş.", (int)HttpStatusCode.Gone);
        public static AppException OrderTrackingLinkTokenRequired => new("ORDERTRACK_010", "Sipariş bağlantısı anahtarı zorunludur.", (int)HttpStatusCode.BadRequest);

        /// <summary>Şirket siteyi Sipariş Takip &amp; İade'de kapatmış: müşteri paneli ve yeni sipariş bağlantısı çalışmaz.</summary>
        public static AppException OrderTrackingSiteNotInUse => new("ORDERTRACK_011", "Bu e-ticaret sitesi sipariş takip uygulamasında kullanıma kapalı.", (int)HttpStatusCode.NotFound);
        public static AppException OrderTrackingExchangeOrderNotSupported => new("ORDERTRACK_012", "Bu e-ticaret sitesinde değişim siparişi buradan açılamıyor; siparişi sitenin panelinden açıp numarasını talebe yazın.", (int)HttpStatusCode.BadRequest);

        /// <summary>İade talebi bir kurala takıldı; <paramref name="reason"/> müşteriye gösterilecek nedendir (başka uygulamadan açılan talep).</summary>
        public static AppException OrderReturnRejected(string reason) => new(OrderReturnRejectedCode, reason, (int)HttpStatusCode.BadRequest);
        public const string OrderReturnRejectedCode = "ORDERTRACK_013";

        /// <summary>Sitedeki sipariş bir müşteri kaydına bağlı değil: kişiye özel çek / kupon açılamaz.</summary>
        public static AppException OrderTrackingOrderCustomerMissing(string siteName) => new("ORDERTRACK_014", $"Siparişin {siteName} sitesinde bağlı olduğu müşteri kaydı bulunamadı; bu işlemi sitenizin kendi panelinden yapın.", (int)HttpStatusCode.Conflict);

        /// <summary>Site hediye çekini (kupon / indirim kodu) açmadı ya da istenen tutarla açmadı; müşteriye kod gitmez.</summary>
        public static AppException OrderTrackingGiftVoucherRejected(string siteName, string? reason) => new("ORDERTRACK_015", $"Hediye çeki {siteName} sitesinde açılamadı, müşteriye kod gönderilmedi.{(string.IsNullOrWhiteSpace(reason) ? string.Empty : $" Sitenin cevabı: {reason.Trim()}")} Çeki sitenizin panelinden açıp kodunu yazabilirsiniz.", (int)HttpStatusCode.BadGateway);

        /// <summary>Site siparişin iade durumunu (etiketini) değiştirmedi.</summary>
        public static AppException OrderTrackingSiteOrderUpdateRejected(string siteName, string? reason) => new("ORDERTRACK_016", $"{siteName} siparişi güncellemedi.{(string.IsNullOrWhiteSpace(reason) ? string.Empty : $" Sitenin cevabı: {reason.Trim()}")}", (int)HttpStatusCode.BadGateway);

        // ── Telefonla doğrulama (SMS kodu yerine siparişin telefonu yazılır) ──
        public static AppException OrderTrackingPhoneInvalid => new("ORDERTRACK_017", "Telefon numarası en az 10 haneli olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderTrackingPhoneMismatch => new("ORDERTRACK_018", "Telefon numarası siparişteki numarayla uyuşmuyor.", (int)HttpStatusCode.BadRequest);

        /// <summary>Aynı siparişe kısa sürede çok yanlış numara girildi; bir süre telefonla doğrulama kapalıdır (SMS kodu çalışır).</summary>
        public static AppException OrderTrackingPhoneAttemptsExceeded => new("ORDERTRACK_019", "Çok fazla yanlış telefon numarası girildi, lütfen bir süre sonra tekrar deneyin.", (int)HttpStatusCode.TooManyRequests);

        /// <summary>
        /// Müşteri sayfasının siparişle çalışan ucuna doğrulama anahtarı gelmedi, başka siparişin anahtarı geldi ya da süresi doldu.
        /// 401 değil 403'tür: 401 panelde oturumu kapatır.
        /// </summary>
        public static AppException OrderTrackingAccessRequired => new("ORDERTRACK_020", "Sipariş doğrulanmadı ya da doğrulamanın süresi doldu; siparişi yeniden doğrulayın.", (int)HttpStatusCode.Forbidden);

        /// <summary>Mağaza bu doğrulama yolunu kapattı (Ayarlar → Doğrulama ve Erişim → Doğrulama yöntemi); sayfa öteki yolu gösterir.</summary>
        public static AppException OrderTrackingVerifyMethodDisabled => new("ORDERTRACK_021", "Bu doğrulama yöntemi mağazada kullanılmıyor; sayfayı yenileyip siparişinizi diğer yöntemle doğrulayın.", (int)HttpStatusCode.BadRequest);

        /// <summary>Aynı siparişe kısa sürede çok yanlış SMS kodu girildi; bir süre kodla doğrulama kapalıdır (kod tahmini yapılamasın).</summary>
        public static AppException OrderTrackingCodeAttemptsExceeded => new("ORDERTRACK_022", "Çok fazla yanlış kod girildi, lütfen bir süre sonra yeni kod isteyip tekrar deneyin.", (int)HttpStatusCode.TooManyRequests);

        // ── Müşteri doğrulama kodu (SMS) ──
        public static AppException VerificationCodeNotFound => new("VERIFICATION_001", "Doğrulama kodu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException VerificationCodeInvalid => new("VERIFICATION_002", "Doğrulama kodu geçersiz veya artık kullanılamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException VerificationCodeReferenceRequired => new("VERIFICATION_003", "Doğrulama kodu için belge numarası (ReferenceNumber) zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException VerificationCodeExpired => new("VERIFICATION_005", "Doğrulama kodunun süresi doldu, yeni kod isteyin.", (int)HttpStatusCode.BadRequest);
        public static AppException VerificationCodeTooFrequent => new("VERIFICATION_006", "Aynı belge için çok sık kod istendi, lütfen biraz bekleyin.", (int)HttpStatusCode.TooManyRequests);

        /// <summary>Aynı belgeye bir saatte gönderilebilecek kod sayısı doldu (müşterinin telefonuna SMS yağdırılmasın).</summary>
        public static AppException VerificationCodeHourlyLimit => new("VERIFICATION_007", "Bu sipariş için bir saatte gönderilebilecek kod sayısı doldu, lütfen daha sonra tekrar deneyin.", (int)HttpStatusCode.TooManyRequests);

        /// <summary>
        /// Benzersiz 6 haneli kod üretilemediğinde (aynı şirket + sağlayıcıda tüm denemeler çakıştı).
        /// </summary>
        public static AppException VerificationCodeGenerationFailed => new("VERIFICATION_004", "Benzersiz doğrulama kodu üretilemedi, lütfen tekrar deneyin.", (int)HttpStatusCode.InternalServerError);

        // ── Marketplace Customer (siparişlerden türetilen müşteri araması) ──
        public static AppException MarketplaceCustomerFilterRequired => new("MARKETPLACE_001", "Müşteri araması için customerId, email, name veya phone alanlarından en az biri zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException MarketplaceCustomerInvalidDateRange => new("MARKETPLACE_002", "startDate, endDate değerinden büyük olamaz.", (int)HttpStatusCode.BadRequest);

        // ── Nebim (Integrator ya da SQL Server bağlantısı) ──
        public static AppException NebimIntegratorConnectionFailed => new("NEBIM_001", "Nebim Integrator bağlantısı kurulamadı.", (int)HttpStatusCode.BadGateway);
        public static AppException NebimProcNameRequired => new("NEBIM_002", "Çalıştırılacak sorgu adı (ProcName) zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException NebimCustomQueryNotFound => new("NEBIM_003", "Özel sorgu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException NebimProcNameReserved => new("NEBIM_005", "Bu prosedür yalnız Nebim kurulumunda kullanılır, çalıştırılamaz.", (int)HttpStatusCode.Forbidden);
        public static AppException NebimCustomQueryInUse(int reportCount) => new("NEBIM_004", $"Bu sorguyu {reportCount} kayıtlı rapor kullanıyor; silinirse raporlar açılmaz. Sohbette kullanılmasını istemiyorsanız sorguyu kapatın.", (int)HttpStatusCode.Conflict);

        /// <summary>
        /// Nebim Integrator'dan dönen dinamik hata mesajları için factory method.
        /// </summary>
        public static AppException NebimIntegratorError(string? detail = null) =>
            new("NEBIM_API", detail ?? "Nebim Integrator hatası.", (int)HttpStatusCode.BadGateway);

        public const string NebimSqlConnectionFailedCode = "NEBIM_006";
        public static AppException NebimSqlConnectionFailed(string reason) => new(NebimSqlConnectionFailedCode, reason, (int)HttpStatusCode.BadGateway);
        public static AppException NebimPostRequiresIntegrator => new("NEBIM_007", "Nebim'e kayıt yazmak için Nebim Integrator gerekir; SQL Server bağlantısıyla yalnız okunur.", (int)HttpStatusCode.Conflict);
        public static AppException NebimSqlProcNotAllowed => new("NEBIM_008", "SQL Server bağlantısıyla yalnız BGZHUB'ın kurduğu okuma prosedürleri (ai_...) çalıştırılır.", (int)HttpStatusCode.Forbidden);

        /// <summary>
        /// Nebim veritabanında çalışan prosedürün hatası (SQL Server bağlantısı).
        /// </summary>
        public static AppException NebimSqlError(string detail) => new("NEBIM_SQL", detail, (int)HttpStatusCode.BadGateway);

        // ── CloudinarySetting ──
        public static AppException CloudinarySettingNotFound => new("CLOUDINARY_001", "Cloudinary ayarı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── AwsS3Setting ──
        public static AppException AwsS3SettingNotFound => new("AWS_S3_001", "AWS S3 ayarı bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Deploy (terminalden client / API yayını) ──
        public static AppException DeployPackageMissing => new("DEPLOY_001", "Yayın paketi (zip) gönderilmedi.", (int)HttpStatusCode.BadRequest);
        public static AppException DeployPackageInvalid(string detail) => new("DEPLOY_002", $"Yayın paketi geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException DeployInProgress => new("DEPLOY_003", "Başka bir yayın sürüyor; bitince tekrar deneyin.", (int)HttpStatusCode.Conflict);
        public static AppException DeployClientFolderNotConfigured => new("DEPLOY_004", "Client klasörü ayarı boş: sunucudaki appsettings.json'a Deploy:ClientFolderPath yazılmalı.", (int)HttpStatusCode.BadRequest);
        public static AppException DeployClientFolderNotFound(string path) => new("DEPLOY_005", $"Client klasörü sunucuda bulunamadı: {path}", (int)HttpStatusCode.BadRequest);

        // ── ExchangeRate (Döviz Kurları) ──
        public static AppException ExchangeRateInvalidDateRange => new("EXCHANGE_RATE_001", "Başlangıç tarihi bitiş tarihinden sonra olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ExchangeRateDateRangeTooLong(int maxDays) => new("EXCHANGE_RATE_002", $"Tarih aralığı en fazla {maxDays} gün olabilir.", (int)HttpStatusCode.BadRequest);

        // ── PushNotification (Telefon Bildirimleri) ──
        public static AppException PushSubscriptionInvalid => new("PUSH_001", "Bu tarayıcının bildirim adresi desteklenmiyor.", (int)HttpStatusCode.BadRequest);
        public static AppException PushSubscriptionNotFound => new("PUSH_002", "Bu cihazda bildirimler açık değil.", (int)HttpStatusCode.NotFound);
        public static AppException PushNotificationTypeNotFound(string code) => new("PUSH_003", $"Bildirim tipi bulunamadı: {code}", (int)HttpStatusCode.BadRequest);
        public static AppException PushNotificationParameterInvalid(string typeName, int min, int max) => new("PUSH_004", $"\"{typeName}\" ayarı {min} ile {max} arasında olmalı.", (int)HttpStatusCode.BadRequest);
        public static AppException NotificationSmsTerminalRequired(string appName) => new("PUSH_005", $"{appName} bildirimlerini SMS olarak göndermek için şirketinizde açık bir SMS terminali (NetGSM, Telsam) seçin.", (int)HttpStatusCode.BadRequest);
        public static AppException NotificationSmsTerminalInvalid => new("PUSH_006", "Seçilen SMS terminali şirketinizde bulunamadı.", (int)HttpStatusCode.BadRequest);
    }
}
