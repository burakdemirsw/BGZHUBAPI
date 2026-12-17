using System;

namespace CartReminder.Domain.Constants;

/// <summary>
/// Sepet Hatırlatma uygulamasının sabit kodları. Durum kodları SQL'deki CHECK kısıtlarıyla aynıdır; biri değişirse migration da
/// değişir.
/// </summary>
public static class CartReminderCodes
{
    /// <summary>dbo.CartReminderMessages.StatusCode</summary>
    public static class MessageStatuses
    {
        /// <summary>Ödemesiz sipariş bulundu; gönderim saatini ya da sitenin yeniden okunmasını bekliyor.</summary>
        public const byte Waiting = 1;

        /// <summary>
        /// Gönderim başladı. Sonuç yazılamadıysa bu durumda kalır ve bir daha gönderilmez: SMS gitmiş olabilir, siparişe ikinci
        /// SMS gitmemelidir.
        /// </summary>
        public const byte Sending = 2;
        public const byte Sent = 3;
        public const byte Failed = 4;

        /// <summary>SMS gerekmedi ya da gönderilemezdi; nedeni <see cref="Reasons"/>.</summary>
        public const byte Skipped = 5;
    }

    /// <summary>dbo.CartReminderMessages.ReasonCode — SMS'in neden gitmediği (SMS firmasının kendi kodları da yazılır).</summary>
    public static class Reasons
    {
        /// <summary>Müşteri bu arada ödedi ya da mağaza siparişi işleme aldı.</summary>
        public const string Paid = "CARTREMINDER_PAID";

        /// <summary>Sipariş havale, kapıda ödeme gibi sonradan ödenecek bir yöntemle verilmiş.</summary>
        public const string OfflinePayment = "CARTREMINDER_OFFLINE";

        /// <summary>Sipariş iptal edilmiş, silinmiş ya da pazaryeri siparişi.</summary>
        public const string Closed = "CARTREMINDER_CLOSED";

        /// <summary>Müşteri bu siparişten sonra başka bir sipariş verip tamamlamış.</summary>
        public const string OrderedAgain = "CARTREMINDER_REORDER";

        public const string OrderNotFound = "CARTREMINDER_ORDER";
        public const string PhoneMissing = "CARTREMINDER_PHONE";

        /// <summary>Üyenin sitede SMS izni yok (ayar: yalnız SMS izni olanlara).</summary>
        public const string NoPermission = "CARTREMINDER_PERMISSION";

        /// <summary>Aynı numaraya yakın zamanda başka bir sipariş için hatırlatma gitti.</summary>
        public const string Cooldown = "CARTREMINDER_COOLDOWN";

        /// <summary>Sipariş tutarı ayardaki en az tutarın altında.</summary>
        public const string BelowMinimum = "CARTREMINDER_AMOUNT";

        /// <summary>Hatırlatma zamanında gönderilemedi (uygulama kapalıydı); geç kalan SMS gitmez.</summary>
        public const string Expired = "CARTREMINDER_EXPIRED";

        /// <summary>Sipariş siteden okunamadı; yeniden denenecek.</summary>
        public const string SourceUnavailable = "CARTREMINDER_SOURCE";

        /// <summary>SMS firmasından cevap alınamadı: SMS gitmiş olabilir, yeniden gönderilmez.</summary>
        public const string ResultUnknown = "CARTREMINDER_UNKNOWN";
    }

    /// <summary>dbo.CartReminderSyncStates.LastRunStatus</summary>
    public static class SyncStatuses
    {
        public const byte Succeeded = 1;
        public const byte Failed = 2;
    }

    /// <summary>dbo.CartReminderVoucherSettings.DiscountType</summary>
    public static class DiscountTypes
    {
        public const string Amount = "amount";
        public const string Percent = "percent";
    }

    /// <summary>E-ticaret sitesi (dbo.ExtensionDefinitions.Code, küçük harf). Yeni site kendi kaynağı ve çek sağlayıcısıyla eklenir.</summary>
    public static class SourceProviders
    {
        public const string Ticimax = "ticimax";
        public const string Ikas = "ikas";
        public const string Shopify = "shopify";
    }

    /// <summary>
    /// Hediye çekinin site başına değişen seçenekleri. Sitenin çek sağlayıcısı karşılığı olanları bildirir; panel olmayanı göstermez,
    /// çek açılırken olmayan seçenek siteye gönderilmez.
    /// </summary>
    public static class VoucherOptions
    {
        /// <summary>En az alışveriş tutarı.</summary>
        public const string MinimumAmount = "minimumAmount";

        /// <summary>Kullanım sayısı.</summary>
        public const string UsageCount = "usageCount";

        /// <summary>İndirimli ürünlerde de geçsin.</summary>
        public const string DiscountedProducts = "discountedProducts";

        /// <summary>Başka kampanyalarla birleşebilsin.</summary>
        public const string Combinable = "combinable";

        public const string FreeShipping = "freeShipping";
        public const string Category = "category";
        public const string Brand = "brand";

        /// <summary>Çekin geçtiği yerler (site, mobil site, Android, iOS).</summary>
        public const string Platforms = "platforms";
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
    }

    /// <summary>Ayarların ilk değerleri ve sınırları; SQL'deki varsayılanlarla aynıdır.</summary>
    public static class Defaults
    {
        /// <summary>Siparişten sonra hatırlatma için beklenen süre (dk).</summary>
        public const int DelayMinutes = 60;
        public const int MinDelayMinutes = 15;
        public const int MaxDelayMinutes = 2880;

        /// <summary>Hatırlatmaların gönderildiği saat aralığı (Türkiye saati).</summary>
        public static readonly TimeOnly SendStart = new(9, 0);
        public static readonly TimeOnly SendEnd = new(21, 0);
        public const string TimeFormat = "HH:mm";

        /// <summary>Aynı numaraya ikinci bir siparişi için SMS gitmeden önce geçecek gün; 0: sınır yok.</summary>
        public const int PhoneCooldownDays = 7;
        public const int MaxPhoneCooldownDays = 90;

        public const decimal MaxAmount = 1_000_000m;

        public const string Template =
            "Merhaba {CustomerName}, {BrandName} mağazasındaki {OrderNumber} numaralı siparişinizin ödemesi tamamlanmadı. Ödemenizi tamamlamak için: {PaymentUrl}";

        public const string VoucherTemplate =
            "Merhaba {CustomerName}, {BrandName} mağazasındaki siparişiniz yarım kaldı. Size özel {VoucherValue} indirim çekiniz: {VoucherCode} (son gün {VoucherEndDate}). Alışverişe dönmek için: {StoreUrl}";
    }

    /// <summary>Hediye çeki ayarlarının ilk değerleri ve sınırları.</summary>
    public static class Voucher
    {
        public const decimal DefaultValue = 10m;
        public const int DefaultValidDays = 7;
        public const int MaxValidDays = 365;
        public const int MaxUsageCount = 100;
        public const string DefaultCodePrefix = "SEPET";
        public const int MaxCodePrefixLength = 10;
    }

    /// <summary>SMS metnindeki yer tutucular. Panel bu listeyi gösterir, metin bunlarla doldurulur.</summary>
    public static class Placeholders
    {
        public const string CustomerName = "{CustomerName}";
        public const string OrderNumber = "{OrderNumber}";
        public const string OrderDate = "{OrderDate}";
        public const string OrderAmount = "{OrderAmount}";
        public const string BrandName = "{BrandName}";

        /// <summary>Siparişin ödeme bağlantısı; site vermediyse mağaza adresi.</summary>
        public const string PaymentUrl = "{PaymentUrl}";
        public const string StoreUrl = "{StoreUrl}";

        public const string VoucherCode = "{VoucherCode}";
        public const string VoucherValue = "{VoucherValue}";
        public const string VoucherMinimumAmount = "{VoucherMinimumAmount}";
        public const string VoucherEndDate = "{VoucherEndDate}";
    }
}
