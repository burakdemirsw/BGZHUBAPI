using System;

namespace Domain.Entities
{
    /// <summary>
    /// Şirketin AI kredisi (dbo.AiCreditWallets). Tutarlar USD'dir (AiRequestLogs.CostUsd ile aynı birim); krediye ekranda
    /// çevrilir. Önce dönemin lisans kredisi, bitince biriken kredi harcanır.
    /// </summary>
    public class AiCreditWallet
    {
        public Guid CompanyId { get; set; }

        /// <summary>
        /// Biriken kredi: yüklenen kredi + önceki dönemlerden harcanmadan kalan lisans kredisi. Ay sonunda da lisans bitince de
        /// silinmez. Son cevap krediyi aşarsa biraz eksiye düşebilir.
        /// </summary>
        public decimal LoadedUsd { get; set; }

        /// <summary>Son yüklemenin büyüklüğü; "azalıyor" uyarısı buna göre hesaplanır.</summary>
        public decimal LastLoadUsd { get; set; }

        /// <summary>Dönemin bağlı olduğu abonelik; abonelik yoksa boş.</summary>
        public Guid? PeriodSubscriptionId { get; set; }
        public DateTime? PeriodStart { get; set; }
        public DateTime? PeriodEnd { get; set; }

        /// <summary>Paketin bu dönem için verdiği kredi; null = sınırsız.</summary>
        public decimal? PeriodAllowanceUsd { get; set; }
        public decimal PeriodUsedUsd { get; set; }

        /// <summary>Gönderilmiş en yüksek uyarı (AiCreditAlertLevels); yüklemede ve yeni dönemde sıfırlanır.</summary>
        public byte AlertLevel { get; set; }
        public DateTime UpdatedDate { get; set; }
    }
}
