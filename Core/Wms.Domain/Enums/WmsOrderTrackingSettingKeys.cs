namespace Wms.Domain.Enums
{
    /// <summary>
    /// Runtime'ın okuduğu dbo.WmsOrderTrackingSettingDefinitions.SettingKey değerleri. Tanımın kendisi
    /// (tip, giriş biçimi, varsayılan) veritabanındadır; panelden eklenen diğer anahtarlar koda dokunmadan okunur.
    /// </summary>
    public static class WmsOrderTrackingSettingKeys
    {
        /// <summary>Doğrulama ekranındaki marka adı; boşsa şirketin adı kullanılır.</summary>
        public const string BrandName = "brand_name";

        /// <summary>Doğrulama ekranındaki logonun adresi.</summary>
        public const string LogoUrl = "logo_url";

        /// <summary>Müşteri sayfasının vurgu rengi (#RRGGBB); boşsa uygulamanın rengi kullanılır.</summary>
        public const string AccentColor = "accent_color";

        /// <summary>Müşteri sayfasının tasarımı (<see cref="OrderTrackingPanelThemes"/>); boşsa Klasik.</summary>
        public const string PanelTheme = "panel_theme";

        /// <summary>Sorgulama ekranının başlığı; boşsa sayfanın kendi metni yazar.</summary>
        public const string SearchTitle = "search_title";

        /// <summary>Sorgulama ekranında başlığın altındaki açıklama; boşsa sayfanın kendi metni yazar.</summary>
        public const string SearchDescription = "search_description";

        /// <summary>Müşteri sayfasının altındaki destek telefonu.</summary>
        public const string SupportPhone = "support_phone";

        /// <summary>Müşteri sayfasının altındaki WhatsApp numarası; ülke koduyla, yalnız rakam (905321234567).</summary>
        public const string SupportWhatsapp = "support_whatsapp";

        /// <summary>Müşteri sayfasının altındaki destek e-postası.</summary>
        public const string SupportEmail = "support_email";

        /// <summary>KVKK aydınlatma metninin adresi (https).</summary>
        public const string PrivacyNoticeUrl = "privacy_notice_url";

        /// <summary>
        /// Müşterinin siparişine nasıl ulaşacağı (Domain.Enums.OrderVerifyMethods): both (müşteri seçer, varsayılan), sms (yalnız
        /// SMS kodu), phone (yalnız siparişteki telefon numarası). Doğrulama uçları da uygular.
        /// </summary>
        public const string OrderVerifyMethod = "order_verify_method";

        /// <summary>Doğrulama SMS'ini gönderecek extension kodu (netgsm, telsam).</summary>
        public const string SmsExtensionCode = "sms_extension_code";

        /// <summary>
        /// Uygulamada kullanılan e-ticaret siteleri, virgülle ayrılmış extension kodları (ticimax,ikas). Ayar hiç
        /// kaydedilmediyse şirkette etkin bütün siteler, boş kaydedildiyse hiçbiri kullanılmaz.
        /// </summary>
        public const string EcommerceExtensionCodes = "ecommerce_extension_codes";

        /// <summary>İade talebinden sonra paketin kargoya verilmesi için tanınan gün sayısı (panel ayarı).</summary>
        public const string ReturnShippingDayLimit = "return_shipping_day_limit";

        /// <summary>İade talebinin geçerli kalacağı gün sayısı; müşteriye gösterilen son tarih bundan hesaplanır.</summary>
        public const string ReturnClaimValidDayLimit = "return_claim_valid_day_limit";

        /// <summary>İade talebi oluşturulduğunda müşteriye gidecek SMS metni ({claimNumber}, {orderNumber}, {brandName}, {note}, {cargoCode}).</summary>
        public const string ReturnClaimCreatedSmsTemplate = "return_claim_created_sms";

        /// <summary>İade talebi onaylandığında müşteriye gidecek SMS metni ({claimNumber}, {orderNumber}, {brandName}, {note}, {cargoCode}).</summary>
        public const string ReturnClaimApprovedSmsTemplate = "return_claim_approved_sms";

        /// <summary>İade talebi reddedildiğinde müşteriye gidecek SMS metni ({claimNumber}, {orderNumber}, {brandName}, {note}, {cargoCode}).</summary>
        public const string ReturnClaimRejectedSmsTemplate = "return_claim_rejected_sms";

        /// <summary>İade talebi oluşturulduğunda SMS gönderilsin mi; kaydedilmediyse gönderilir.</summary>
        public const string ReturnClaimCreatedSmsEnabled = "return_claim_created_sms_enabled";

        /// <summary>İade talebi onaylandığında SMS gönderilsin mi; kaydedilmediyse gönderilir.</summary>
        public const string ReturnClaimApprovedSmsEnabled = "return_claim_approved_sms_enabled";

        /// <summary>İade talebi reddedildiğinde SMS gönderilsin mi; kaydedilmediyse gönderilir.</summary>
        public const string ReturnClaimRejectedSmsEnabled = "return_claim_rejected_sms_enabled";
    }
}
