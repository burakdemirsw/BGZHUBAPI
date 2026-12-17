namespace CartReminder.Application.DTOs;

/// <summary>
/// Sepet Hatırlatma uygulamasının telefon bildirimi tipleri (dbo.PushNotificationTypes.Code). Tipler
/// CartReminderPushNotificationTypeProvider'da tanımlıdır; şirket Bildirimler bölümünden aç / kapatır.
/// </summary>
public static class CartReminderPushTypes
{
    /// <summary>Uygulama Tanımları'ndaki uygulama kodu.</summary>
    public const string AppCode = "CART_REMINDER";

    /// <summary>Hatırlatmalar ekranı; bildirimi bu ekranı görenler alır ve bildirim burayı açar.</summary>
    public const string MessagesMenuUrl = "/cart-reminder";

    /// <summary>Hatırlatmalar gitmiyor: site okunamıyor ya da SMS firması kabul etmiyor.</summary>
    public const string Failed = "CART_REMINDER_FAILED";
}
