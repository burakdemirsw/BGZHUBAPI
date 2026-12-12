namespace OrderSms.Domain.Constants;

/// <summary>
/// E-Ticaret SMS modülünün sabit kodları. Durum kodları SQL'deki CHECK kısıtlarıyla aynıdır; biri değişirse migration da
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

        /// <summary>Metin takip numarası istiyor, sipariş henüz takip numarası almadı; sonraki turlarda yeniden bakılır.</summary>
        public const byte WaitingTracking = 4;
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
    }

    /// <summary>ISmsSenderService'in gönderebildiği SMS terminalleri (dbo.ExtensionDefinitions.Code, küçük harf).</summary>
    public static class SmsProviders
    {
        public const string NetGsm = "netgsm";
        public const string Telsam = "telsam";

        public static readonly string[] All = [NetGsm, Telsam];
    }

    /// <summary>dbo.ExtensionCategories.Code — modülün seçtirdiği eklenti grupları.</summary>
    public static class ExtensionCategories
    {
        public const string Website = "website";

        /// <summary>SMS terminalleri (Telsam, NetGSM) veritabanında "santral" kategorisindedir.</summary>
        public const string SmsTerminal = "santral";

        public const string Cargo = "kargo";
    }

    /// <summary>Gönderim kaydına yazılan modül hata kodları (sağlayıcı kodlarından ayrılsın diye ORDERSMS_ önekli).</summary>
    public static class ErrorCodes
    {
        /// <summary>Siparişte geçerli cep telefonu yok; tekrar denenmez.</summary>
        public const string PhoneMissing = "ORDERSMS_PHONE";

        /// <summary>Takip numarası beklenirken süre doldu.</summary>
        public const string TrackingTimeout = "ORDERSMS_TRACKING";

        /// <summary>SMS terminali çağrısı exception verdi.</summary>
        public const string SendException = "ORDERSMS_SEND";

        /// <summary>Takip numarası beklenirken durumun SMS metni kapatıldı.</summary>
        public const string TemplateDisabled = "ORDERSMS_TEMPLATE";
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
