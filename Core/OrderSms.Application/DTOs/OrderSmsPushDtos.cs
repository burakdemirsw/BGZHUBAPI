namespace OrderSms.Application.DTOs;

/// <summary>
/// E-Ticaret SMS uygulamasının telefon bildirimi tipleri (dbo.PushNotificationTypes.Code). Tipler
/// OrderSmsPushNotificationTypeProvider'da tanımlıdır; şirket Bildirim Ayarları'ndan aç / kapatır.
/// </summary>
public static class OrderSmsPushTypes
{
    /// <summary>Uygulama Tanımları'ndaki uygulama kodu.</summary>
    public const string AppCode = "ORDER_SMS";

    /// <summary>Ayarlar ekranı; "siteden sipariş okunamıyor" bildirimi burayı açar ve onu görenler alır.</summary>
    public const string SettingsMenuUrl = "/order-sms/settings";

    /// <summary>Gönderim Kayıtları ekranı; "SMS'ler gönderilemiyor" bildirimi burayı açar ve onu görenler alır.</summary>
    public const string MessagesMenuUrl = "/order-sms/messages";

    /// <summary>E-ticaret sitesinden siparişler okunamıyor (yalnız sorun ilk başladığında).</summary>
    public const string SourceFailed = "ORDER_SMS_SOURCE_FAILED";

    /// <summary>SMS'ler gönderilemiyor (toplu; deneme hakkı biten ya da SMS ayarı eksik olan kayıtlar).</summary>
    public const string SendFailed = "ORDER_SMS_SEND_FAILED";
}
