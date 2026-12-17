namespace SmartAlerts.Domain.Constants;

/// <summary>Akıllı Uyarılar uygulamasının sabit kodları.</summary>
public static class SmartAlertCodes
{
    /// <summary>Otomasyonun izlediği konu: önce bu seçilir, olaylar konuya göre listelenir.</summary>
    public static class Subjects
    {
        public const string Product = "PRODUCT";
        public const string Order = "ORDER";
        public const string Customer = "CUSTOMER";
    }

    /// <summary>
    /// Otomasyonun olayı (dbo.SmartAlertAutomations.TriggerCode, dbo.SmartAlerts.RuleCode). Hepsi sitenin bildirimiyle (webhook)
    /// tetiklenir; zamanlanmış okuma yoktur. Eski uyarı kodları (fiyat, sıfır fiyat, iptal, kara liste) aynı kalır: telefon
    /// bildirimi seçimleri ve geçmiş uyarılar bozulmaz.
    /// </summary>
    public static class Triggers
    {
        public const string StockBelow = "STOCK_BELOW";
        public const string StockOut = "STOCK_OUT";
        public const string StockAdded = "STOCK_ADDED";
        public const string BackInStock = "BACK_IN_STOCK";
        public const string PriceDrop = "PRICE_DROP";
        public const string ZeroPrice = "ZERO_PRICE";
        public const string OrderCreated = "ORDER_CREATED";
        public const string OrderCancelled = "ORDER_CANCELLED";
        public const string BlacklistOrder = "BLACKLIST_ORDER";
    }

    /// <summary>Siparişin ortak durumu (dbo.SmartAlertOrders.StatusCode).</summary>
    public static class OrderStatuses
    {
        /// <summary>Tanınmayan durum.</summary>
        public const byte Unknown = 0;

        /// <summary>Kargoya henüz verilmedi.</summary>
        public const byte Waiting = 1;

        /// <summary>Kargoya verildi, teslim ya da iade edildi.</summary>
        public const byte Shipped = 2;

        /// <summary>İptal edildi ya da satışa sayılmıyor (tamamlanmamış sepet, silinen sipariş).</summary>
        public const byte Cancelled = 3;
    }

    /// <summary>Otomasyonun tarih aralığının bugünkü durumu (API'de metin olarak gider); açık / kapalı anahtarından ayrıdır.</summary>
    public static class ScheduleStatuses
    {
        /// <summary>Tarih aralığının içinde ya da tarihi yok.</summary>
        public const string Active = "active";

        /// <summary>Başlangıç tarihi gelmedi.</summary>
        public const string Upcoming = "upcoming";

        /// <summary>Bitiş tarihi geçti.</summary>
        public const string Ended = "ended";
    }

    /// <summary>Uyarının ekrandaki durumu (API'de metin olarak gider).</summary>
    public static class AlertStatuses
    {
        public const string Open = "open";
        public const string Dismissed = "dismissed";
        public const string Resolved = "resolved";
    }
}
