using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Abonelik paketi. Limitlerde 0 = sınırsız.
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

        /// <summary>Deneme paketi: şirket yalnız bir kez kullanabilir, satın alınmaz.</summary>
        public bool IsTrial { get; set; }

        /// <summary>Deneme paketinde 0'dan büyükse yeni açılan şirkete bu kadar gün kendiliğinden başlar.</summary>
        public int TrialDays { get; set; }

        /// <summary>Fiyat gösterilmez, kartla alınamaz: müşteri teklif ister.</summary>
        public bool IsCustomPrice { get; set; }

        // Navigation
        public virtual ICollection<Subscription> Subscriptions { get; set; } = [];
        public virtual ICollection<PlanApp> PlanApps { get; set; } = [];
    }
}
