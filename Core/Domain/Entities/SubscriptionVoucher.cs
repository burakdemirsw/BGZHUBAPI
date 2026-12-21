using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Abonelik ve Kredi sepetinde kullanılan hediye çeki (dbo.SubscriptionVouchers; Lisanslar &gt; Hediye Çekleri). Müşteri kodu
    /// Sepetim'e yazar, indirim (tutar ya da oran) KDV'den önce sepetten düşer. CompanyId boşsa herkese açık kampanya kodudur,
    /// doluysa yalnız o şirket kullanır. Bir şirket aynı çeki bir kez kullanır.
    /// </summary>
    public class SubscriptionVoucher : BaseEntity
    {
        /// <summary>Müşterinin yazdığı kod; büyük harf, tekil.</summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>Sistem Yöneticisi'nin notu (ör. "Yılbaşı kampanyası"); müşteriye gösterilmez.</summary>
        public string? Name { get; set; }

        /// <summary>SubscriptionVoucherTypes: PERCENT (oran) ya da AMOUNT (tutar).</summary>
        public string DiscountType { get; set; } = string.Empty;

        /// <summary>Oranda yüzde (1 - 99), tutarda CurrencyCode cinsinden KDV hariç indirim.</summary>
        public decimal DiscountValue { get; set; }

        /// <summary>Tutarın ve en az sepet tutarının para birimi (TRY, USD, EUR); ödeme anındaki kurla TL'ye çevrilir.</summary>
        public string CurrencyCode { get; set; } = "USD";

        /// <summary>Sepetin KDV hariç en az tutarı (CurrencyCode); 0 = sınırsız.</summary>
        public decimal MinAmount { get; set; }

        /// <summary>İndirim AI kredisine de uygulanır; kapalıysa yalnız lisanslardan düşer.</summary>
        public bool AppliesToCredit { get; set; }

        /// <summary>Yalnız bu şirket kullanır; boşsa herkese açık.</summary>
        public Guid? CompanyId { get; set; }

        /// <summary>Gün olarak (saat yok); boşsa hemen / süresiz geçerli. Bitiş günü dahildir.</summary>
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        /// <summary>Toplam kullanım hakkı (bütün şirketler); 0 = sınırsız.</summary>
        public int MaxUses { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
