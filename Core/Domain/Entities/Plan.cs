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
        public string? Description { get; set; }
        public decimal PriceMonthly { get; set; }
        public decimal? PriceYearly { get; set; }

        // Chat Limitleri
        public int? MaxChatCount { get; set; }
        public int? MaxMessageCount { get; set; }
        public int MarketplaceReplyRatio { get; set; } = 3;

        // Kanal & Kullanıcı
        public int? MaxConnectedChannels { get; set; }
        public int? MaxUserCount { get; set; }

        // Ürün
        public int? MaxProductCount { get; set; }

        // Özellikler
        public bool HasAllIntegrations { get; set; }
        public bool HasAllCommunicationChannels { get; set; }

        public int SortOrder { get; set; }
        public bool IsActive { get; set; }

        // Navigation
        public virtual ICollection<Subscription> Subscriptions { get; set; } = [];
    }
}
