namespace SmartAlerts.Domain.Constants;

/// <summary>Akıllı Uyarılar uygulamasının sabit kodları.</summary>
public static class SmartAlertCodes
{
    /// <summary>Uyarı durumları (dbo.SmartAlerts.RuleCode, dbo.SmartAlertRuleSettings.RuleCode).</summary>
    public static class Rules
    {
        public const string BestSellerOut = "BEST_SELLER_OUT";
        public const string BestSellerLow = "BEST_SELLER_LOW";
        public const string ShipDeadline = "SHIP_DEADLINE";
        public const string OrderFlowStopped = "ORDER_FLOW_STOPPED";
        public const string PriceDrop = "PRICE_DROP";
        public const string ReturnRate = "RETURN_RATE";
        public const string BlacklistOrder = "BLACKLIST_ORDER";
    }

    /// <summary>Siparişin kanallar arası ortak durumu (dbo.SmartAlertOrders.StatusCode).</summary>
    public static class OrderStatuses
    {
        /// <summary>Tanınmayan durum: satışa sayılır, kargo süresi uyarısına girmez.</summary>
        public const byte Unknown = 0;

        /// <summary>Kargoya henüz verilmedi.</summary>
        public const byte Waiting = 1;

        /// <summary>Kargoya verildi, teslim ya da iade edildi.</summary>
        public const byte Shipped = 2;

        /// <summary>İptal edildi ya da paketi bölündüğü için yerine yenileri açıldı; satışa sayılmaz.</summary>
        public const byte Cancelled = 3;
    }

    /// <summary>Uyarının ekrandaki durumu (API'de metin olarak gider).</summary>
    public static class AlertStatuses
    {
        public const string Open = "open";
        public const string Dismissed = "dismissed";
        public const string Resolved = "resolved";
    }
}
