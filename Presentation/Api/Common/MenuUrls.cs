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
}
