using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Abonelik ödeme kaydı
    /// </summary>
    public class SubscriptionPayment : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid SubscriptionId { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "USD";
        public string? PaymentMethod { get; set; }
        public DateTime PaymentDate { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }

        // Navigation
        public virtual Company? Company { get; set; }
        public virtual Subscription? Subscription { get; set; }
    }
}
