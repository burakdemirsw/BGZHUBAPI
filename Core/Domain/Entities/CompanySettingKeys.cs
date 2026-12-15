namespace Domain.Entities
{
    /// <summary>
    /// Runtime'ın okuduğu dbo.CompanySettingDefinitions.Key değerleri. Tanımın kendisi (tip, varsayılan, kategori)
    /// veritabanındadır; panelden eklenen diğer anahtarlar koda dokunmadan okunabilir.
    /// </summary>
    public static class CompanySettingKeys
    {
        public const string TwoFactorAuthEnabled = "two_factor_auth_enabled";
        public const string AutoReplyEnabled = "auto_reply_enabled";
        public const string WorkHoursEnabled = "work_hours_enabled";
        public const string WorkHoursStart = "work_hours_start";
        public const string WorkHoursEnd = "work_hours_end";

        /// <summary>Müşteri doğrulama kodunun (SMS) geçerlilik süresi, saniye. Varsayılan 120.</summary>
        public const string VerificationCodeLifetimeSeconds = "verification_code_lifetime_seconds";

        /// <summary>Aynı belge için iki kod isteği arasındaki en az süre, saniye. Varsayılan 60.</summary>
        public const string VerificationCodeResendIntervalSeconds = "verification_code_resend_interval_seconds";

        /// <summary>
        /// Sipariş tarihinden itibaren iade talebinin açılabileceği gün sayısı. Varsayılan 15, 0 = sınırsız.
        /// Talep açıldıktan sonraki geçerlilik süresi ayrı ayardır (<c>return_claim_valid_day_limit</c>).
        /// </summary>
        public const string ReturnClaimRequestDayLimit = "return_claim_request_day_limit";

        /// <summary>
        /// Müşteri sipariş takip sayfasından iade talebi açabilir mi. Varsayılan true; kapalıyken bütün siparişler iadeye
        /// kapanır, açılmış talepler etkilenmez.
        /// </summary>
        public const string ReturnClaimRequestEnabled = "return_claim_request_enabled";

        /// <summary>
        /// İade talebi yalnız teslim edilen siparişe açılır mı. Varsayılan false: teslimat şartı yalnız kapıda ödemeli
        /// siparişlerdedir; açıkken havale ve kartla ödenen siparişte de talep teslimattan sonra açılır.
        /// </summary>
        public const string ReturnClaimRequiresDelivery = "return_claim_requires_delivery";

        /// <summary>
        /// Müşteriye gönderilen sipariş bağlantısının (SMS doğrulamasız erişim) geçerlilik süresi, gün. Varsayılan 30.
        /// </summary>
        public const string OrderTrackingLinkLifetimeDays = "order_tracking_link_lifetime_days";
    }

    /// <summary>dbo.CompanySettingDefinitions.DataType değerleri.</summary>
    public static class CompanySettingDataTypes
    {
        public const string Int = "int";
        public const string Decimal = "decimal";
        public const string Bool = "bool";
        public const string String = "string";

        /// <summary>Günün saati, HH:mm biçiminde saklanır.</summary>
        public const string Time = "time";

        public static readonly string[] All = [Int, Decimal, Bool, String, Time];
    }
}
