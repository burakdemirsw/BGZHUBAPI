using System;
using Domain.Entities.Common;

namespace OrderTracking.Domain.Entities
{
    /// <summary>
    /// dbo.OrderTrackingUsageEvents — müşterinin sipariş takip sayfasında yaptığı bir işlem (sayfayı açma, siparişi
    /// görme, iade talebi ...). Kişisel bilgi ve sipariş numarası tutulmaz: <see cref="VisitorId"/> tarayıcıda üretilen
    /// rastgele değerdir, yalnızca kaç ayrı kişinin yaptığını saymak içindir.
    /// </summary>
    public class OrderTrackingUsageEvent : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>dbo.ExtensionDefinitions (Id) — müşterinin siparişini sorguladığı site.</summary>
        public Guid ExtensionId { get; set; }

        public Guid VisitorId { get; set; }

        /// <summary><c>OrderTrackingUsageCodes.EventTypes</c>: yapılan işlem.</summary>
        public string EventType { get; set; } = string.Empty;

        /// <summary><c>OrderTrackingUsageCodes.Sources</c>: sayfaya nereden gelindiği (panel ya da gönderilen bağlantı).</summary>
        public string Source { get; set; } = string.Empty;

        /// <summary>
        /// Sayfanın açıldığı sitenin alan adı (www.magaza.com); adresin devamı tutulmaz. Doğrudan açıldıysa ya da tarayıcı
        /// bildirmediyse boş.
        /// </summary>
        public string? ReferrerHost { get; set; }
    }
}
