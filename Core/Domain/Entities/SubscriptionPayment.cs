using System;
using System.Collections.Generic;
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

        /// <summary>Tek lisans alındıysa o; ödemenin bütün lisansları SubscriptionPaymentItem'dadır.</summary>
        public Guid? PlanId { get; set; }
        public string? BillingPeriod { get; set; }

        /// <summary>Müşterinin gördüğü açıklama (ör. "Profesyonel Plan · Yıllık").</summary>
        public string? Description { get; set; }

        /// <summary>
        /// Ödemede AI kredisi varsa verilecek kredi (USD) ve hesaplandığı kâr payı / dolar kuru. Ödeme başlarken belirlenir:
        /// müşteri öderken kur ya da ayar değişse de gördüğü krediyi alır.
        /// </summary>
        public decimal? AiCreditUsd { get; set; }
        public decimal? AiCreditMarginPercent { get; set; }
        public decimal? AiCreditUsdRate { get; set; }

        /// <summary>
        /// Sepette kullanılan hediye çeki (Lisanslar &gt; Hediye Çekleri); kod ödeme anındaki hâliyle saklanır, çek silinse de
        /// kalır. DiscountAmount KDV hariç TL indirimdir.
        /// </summary>
        public Guid? VoucherId { get; set; }
        public string? VoucherCode { get; set; }
        public decimal? DiscountAmount { get; set; }

        // Tahsil edilen Amount'un nasıl bulunduğu: satırların (Items) TL toplamı - DiscountAmount = NetAmount, + KDV = Amount.
        // ListPrice, ListCurrency'deki satırların toplamıdır (indirimsiz); havaleyle alınan kredide yüklenen TL ve kur 1
        public decimal? ListPrice { get; set; }
        public string? ListCurrency { get; set; }
        public decimal? ExchangeRate { get; set; }
        public decimal? VatRate { get; set; }
        public decimal? NetAmount { get; set; }
        public Guid? UserId { get; set; }

        // Navigation
        public virtual Company? Company { get; set; }
        public virtual Subscription? Subscription { get; set; }
        public virtual ICollection<SubscriptionPaymentItem> Items { get; set; } = [];
    }
}
