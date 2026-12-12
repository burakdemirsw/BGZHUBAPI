using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Şirket aboneliği
    /// </summary>
    public class Subscription : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid PlanId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsActive { get; set; }
        public bool IsCancelled { get; set; }
        public DateTime? CancelledDate { get; set; }
        public Guid? CancelledUserId { get; set; }
        public int TotalMessageLimit { get; set; }
        public int UsedMessageCount { get; set; }
        public int RemainMessageCount { get; set; }

        /// <summary>SubscriptionBillingPeriods: MONTHLY | YEARLY | TRIAL</summary>
        public string BillingPeriod { get; set; } = "MONTHLY";

        /// <summary>Alınan ek AI cevabı. Yalnız paketin aylık hakkı aşılınca harcanır, ay sonunda silinmez.</summary>
        public int ExtraAnswerCount { get; set; }

        // Navigation
        public virtual Company? Company { get; set; }
        public virtual Plan? Plan { get; set; }
        public virtual User? CancelledUser { get; set; }
        public virtual ICollection<SubscriptionPayment> SubscriptionPayments { get; set; } = [];
        public virtual ICollection<SubscriptionUsage> SubscriptionUsages { get; set; } = [];
    }
}
