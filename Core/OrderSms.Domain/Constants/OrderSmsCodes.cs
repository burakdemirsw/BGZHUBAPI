using System;

namespace OrderSms.Domain.Constants;

/// <summary>
/// E-Ticaret SMS uygulamasının sabit kodları. Durum kodları SQL'deki CHECK kısıtlarıyla aynıdır; biri değişirse migration da
/// değişir. Sipariş durumları sabit değildir, dbo.OrderSmsProviderStatuses'tan okunur.
/// </summary>
public static class OrderSmsCodes
{
    /// <summary>dbo.OrderSmsMessages.StatusCode</summary>
    public static class MessageStatuses
    {
        /// <summary>Kayıt açıldı, SMS terminaline gönderiliyor. Sonuç yazılamadıysa bu durumda kalır ve kendiliğinden tekrar gönderilmez.</summary>
        public const byte Sending = 1;
        public const byte Sent = 2;
        public const byte Failed = 3;

        /// <summary>Metin takip numarası istiyor, sipariş henüz takip numarası almadı; takip turlarında yeniden bakılır.</summary>
        public const byte WaitingTracking = 4;

        /// <summary>Metni ve numarası hazır, sessiz saatin bitmesi bekleniyor; süresi gelince takip turu gönderir.</summary>
        public const byte Held = 5;
    }

    /// <summary>dbo.OrderSmsWebhookEvents.StatusCode</summary>
    public static class WebhookEventStatuses
    {
        /// <summary>Kaydedildi, işlenmeyi bekliyor (kuyruk hemen, kaçarsa takip turu işler).</summary>
        public const byte Pending = 1;

        /// <summary>SMS kaydı açıldı (gönderildi, başarısız, takip numarası ya da sessiz saatin bitmesi bekleniyor); sonrası gönderim kaydında izlenir.</summary>
        public const byte Processed = 2;

        /// <summary>SMS gerekmedi: durumun metni kapalı, süre aşıldı, SMS'i daha önce açıldı ya da uygulama kapalı.</summary>
        public const byte Skipped = 3;

        /// <summary>Sipariş siteden okunamadı; deneme hakkı bitene kadar takip turu yeniden dener.</summary>
        public const byte Failed = 4;

        /// <summary>
        /// Sitenin kullanıcı adı / şifresi hatalıydı. Bu tabloda saklanmaz (bildirim eklenti katmanında reddedilir), yalnız
        /// panelin bildirim listesinde döner.
        /// </summary>
        public const byte Rejected = 5;
    }

    /// <summary>dbo.OrderSmsSettings.LookbackHours: son bu kadar saatte durumu değişen siparişlere SMS gider.</summary>
    public static class Lookback
    {
        public const int DefaultHours = 24;
        public const int MinHours = 1;
        public const int MaxHours = 168;
    }

    /// <summary>dbo.OrderSmsSettings: sessiz saatlerin ilk değerleri (Türkiye saati). Şirket açana kadar uygulanmaz.</summary>
    public static class QuietHours
    {
        public static readonly TimeOnly DefaultStart = new(22, 0);
        public static readonly TimeOnly DefaultEnd = new(9, 0);

        /// <summary>İstekte ve yanıtta saatin yazılışı.</summary>
        public const string TimeFormat = "HH:mm";
    }

    /// <summary>Sitenin bildirimi (webhook; Ticimax, ikas, Shopify).</summary>
    public static class Webhook
    {
        /// <summary>Bildirim kayıtları bu kadar gün saklanır.</summary>
        public const int RetentionDays = 30;

        /// <summary>Kuyrukta işlenmemiş kalan bildirimi takip turu bu kadar dakika sonra işler (iki taraf aynı anda işlemesin).</summary>
        public const int PendingGraceMinutes = 2;
    }

    /// <summary>dbo.OrderSmsSyncStates.LastRunStatus</summary>
    public static class SyncStatuses
    {
        public const byte Succeeded = 1;
        public const byte Failed = 2;
    }

    /// <summary>E-ticaret kaynağı (dbo.ExtensionDefinitions.Code, küçük harf).</summary>
    public static class SourceProviders
    {
        public const string Ticimax = "ticimax";

        /// <summary>ikas: durum kodları paket durumudur (<c>orderPackageStatus</c>), bkz. <c>IkasOrderSmsStatus</c>.</summary>
        public const string Ikas = "ikas";

        /// <summary>Shopify: durum kodları iptal, ödeme ve gönderim durumundan tek koda indirilir, bkz. <c>ShopifyOrderSmsStatus</c>.</summary>
        public const string Shopify = "shopify";
    }

    /// <summary>ISmsSenderService'in gönderebildiği SMS terminalleri (dbo.ExtensionDefinitions.Code, küçük harf).</summary>
    public static class SmsProviders
    {
        public const string NetGsm = "netgsm";
        public const string Telsam = "telsam";

        public static readonly string[] All = [NetGsm, Telsam];
    }

    /// <summary>dbo.ExtensionCategories.Code — uygulamanın seçtirdiği eklenti grupları.</summary>
    public static class ExtensionCategories
    {
        public const string Website = "website";

        /// <summary>SMS terminalleri (Telsam, NetGSM) veritabanında "santral" kategorisindedir.</summary>
        public const string SmsTerminal = "santral";

        public const string Cargo = "kargo";
    }

    /// <summary>Gönderim kaydına yazılan uygulama hata kodları (sağlayıcı kodlarından ayrılsın diye ORDERSMS_ önekli).</summary>
    public static class ErrorCodes
    {
        /// <summary>Siparişte geçerli cep telefonu yok; tekrar denenmez.</summary>
        public const string PhoneMissing = "ORDERSMS_PHONE";

        /// <summary>Takip numarası beklenirken süre doldu.</summary>
        public const string TrackingTimeout = "ORDERSMS_TRACKING";

        /// <summary>SMS terminali çağrısı exception verdi.</summary>
        public const string SendException = "ORDERSMS_SEND";

        /// <summary>SMS beklerken (takip numarası ya da sessiz saat) durumun SMS metni kapatıldı.</summary>
        public const string TemplateDisabled = "ORDERSMS_TEMPLATE";

        /// <summary>SMS beklerken siparişin kaynağında (ör. pazaryeri) SMS kapatıldı.</summary>
        public const string ChannelDisabled = "ORDERSMS_CHANNEL";

        /// <summary>Sessiz saat bitti ama SMS zamanında gönderilemedi (uygulama kapalıydı); geç kalan SMS gitmez.</summary>
        public const string HoldExpired = "ORDERSMS_HOLD";
    }

    /// <summary>SMS metnindeki yer tutucular. Panel bu listeyi gösterir, metin bunlarla doldurulur.</summary>
    public static class Placeholders
    {
        public const string CustomerName = "{CustomerName}";
        public const string OrderNumber = "{OrderNumber}";
        public const string OrderDate = "{OrderDate}";
        public const string OrderAmount = "{OrderAmount}";
        public const string CargoCompany = "{CargoCompany}";
        public const string TrackingNumber = "{TrackingNumber}";
        public const string TrackingUrl = "{TrackingUrl}";
        public const string StatusName = "{StatusName}";
        public const string BrandName = "{BrandName}";
    }
}
