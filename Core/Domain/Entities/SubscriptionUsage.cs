using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Abonelik kullanım istatistikleri (dönemsel)
    /// </summary>
    public class SubscriptionUsage : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid SubscriptionId { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public int UsedChatCount { get; set; }
        public int UsedMarketplaceReplyCount { get; set; }
        public int UsedChannelCount { get; set; }
        public int UsedUserCount { get; set; }
        public int UsedProductCount { get; set; }

        // Navigation
        public virtual Company? Company { get; set; }
        public virtual Subscription? Subscription { get; set; }
    }
}
