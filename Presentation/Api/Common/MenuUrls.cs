namespace Api.Common;

/// <summary>
/// Kaydetme yetkisi ekranın menüsüne bağlı uçların menü adresleri (<c>dbo.Menus.Url</c>); menünün adresi değişirse burada da
/// değiştirilir, yoksa ekranda kimse kayıt yapamaz (<see cref="MenuAccessRequiredAttribute"/>).
/// </summary>
public static class MenuUrls
{
    /// <summary>Sipariş Takip &amp; İade → Ayarlar.</summary>
    public const string OrderTrackingSettings = "/otp/settings";

    /// <summary>Akıllı Uyarılar → Uyarı Ayarları.</summary>
    public const string SmartAlertSettings = "/smart-alerts/settings";

    /// <summary>Akıllı Uyarılar → Uyarılar (gerçekleşen uyarıların listesi).</summary>
    public const string SmartAlerts = "/smart-alerts";

    /// <summary>E-Ticaret SMS → Ayarlar.</summary>
    public const string OrderSmsSettings = "/order-sms/settings";

    /// <summary>E-Ticaret SMS → Gönderim Kayıtları.</summary>
    public const string OrderSmsMessages = "/order-sms/messages";

    /// <summary>E-Ticaret SMS → Raporlar.</summary>
    public const string OrderSmsReports = "/order-sms/reports";

    /// <summary>E-Ticaret AI Asistanı → Raporlar (AI / temsilci payı, yanıt süresi, mesai dışı, trafik, kazanç).</summary>
    public const string StorefrontReports = "/storefront/reports";
}
