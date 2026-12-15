namespace SmartAlerts.Application.DTOs;

/// <summary>
/// Akıllı Uyarılar'ın telefon bildirimi tipleri (dbo.PushNotificationTypes.Code): her olay ayrı tiptir, şirket Bildirim
/// Ayarları'ndan aç / kapatır. Aynı olaydan kurulan otomasyonlar aynı tipi kullanır.
/// </summary>
public static class SmartAlertPushTypes
{
    /// <summary>Bildirimin açtığı ekran ve alıcının rolünde olması gereken menü.</summary>
    public const string MenuUrl = "/smart-alerts";

    private const string Prefix = "SA_";

    public static string CodeOf(string triggerCode) => Prefix + triggerCode;
}
