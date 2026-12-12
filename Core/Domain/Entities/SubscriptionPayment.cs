using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Abonelik ödeme kaydı. Kartla ödemede ödeme başlarken (PENDING) yazılır; abonelik ödeme onaylanınca bağlanır.
    /// </summary>
    public class SubscriptionPayment : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid? SubscriptionId { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "USD";
        public string? PaymentMethod { get; set; }
        public DateTime PaymentDate { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }

        /// <summary>SubscriptionPaymentStatuses; eski kayıtlarda boş (IsSuccess'e bakılır).</summary>
        public string? Status { get; set; }
        public Guid? PlanId { get; set; }
        public Guid? AiQuotaPackId { get; set; }
        public string? BillingPeriod { get; set; }

        /// <summary>Müşterinin gördüğü açıklama (ör. "Profesyonel Plan · Yıllık").</summary>
        public string? Description { get; set; }

        /// <summary>Ek AI paketinde alınan cevap sayısı (paket sonradan değişse de alınan değişmez).</summary>
        public int ExtraAnswerCount { get; set; }

        // Tahsil edilen Amount'un nasıl bulunduğu: liste fiyatı × kur = NetAmount, + KDV = Amount
        public decimal? ListPrice { get; set; }
        public string? ListCurrency { get; set; }
        public decimal? ExchangeRate { get; set; }
        public decimal? VatRate { get; set; }
        public decimal? NetAmount { get; set; }
        public Guid? UserId { get; set; }

        // Navigation
        public virtual Company? Company { get; set; }
        public virtual Subscription? Subscription { get; set; }
    }
}
