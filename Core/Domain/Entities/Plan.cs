using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Abonelik planı (Starter, Standard, Pro)
    /// </summary>
    public class Plan : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal PriceMonthly { get; set; }
        public decimal PriceYearly { get; set; }
        public string CurrencyCode { get; set; } = "USD";
        public int MaxMessageCount { get; set; }
        public int MaxConnectedWebsites { get; set; }
        public int MaxUserCount { get; set; }
        public int MaxConnectedSocialMediaAccountCount { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }

        // Navigation
        public virtual ICollection<Subscription> Subscriptions { get; set; } = [];
    }
}
