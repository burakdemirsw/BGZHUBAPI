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

        /// <summary>İade talebi oluşturulduğunda müşteriye gidecek SMS metni ({claimNumber}, {orderNumber}, {brandName}, {note}).</summary>
        public const string ReturnClaimCreatedSmsTemplate = "return_claim_created_sms";

        /// <summary>İade talebi onaylandığında müşteriye gidecek SMS metni ({claimNumber}, {orderNumber}, {brandName}, {note}).</summary>
        public const string ReturnClaimApprovedSmsTemplate = "return_claim_approved_sms";

        /// <summary>İade talebi reddedildiğinde müşteriye gidecek SMS metni ({claimNumber}, {orderNumber}, {brandName}, {note}).</summary>
        public const string ReturnClaimRejectedSmsTemplate = "return_claim_rejected_sms";
    }
}
