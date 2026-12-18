using System;

namespace Domain.Entities
{
    /// <summary>
    /// Şirketin AI kredisi (dbo.AiCreditWallets). Tutarlar USD'dir (AiRequestLogs.CostUsd ile aynı birim); krediye ekranda
    /// çevrilir. Lisansla kredi gelmez; kredi yüklenir ve harcandıkça düşer.
    /// </summary>
    public class AiCreditWallet
    {
        public Guid CompanyId { get; set; }

        /// <summary>
        /// Kalan kredi. Ay sonunda da lisans bitince de silinmez. Uzun cevap kalanı geçince toparlanır, son istek yine de biraz
        /// eksiye düşürebilir; ekranda 0 görünür.
        /// </summary>
        public decimal LoadedUsd { get; set; }

        /// <summary>Son yüklemenin büyüklüğü; "azalıyor" uyarısı buna göre hesaplanır.</summary>
        public decimal LastLoadUsd { get; set; }

        /// <summary>Son yüklemeden bu yana harcanan (kolonun adı eski dönem kredisinden kalır); yüklemede sıfırlanır.</summary>
        public decimal PeriodUsedUsd { get; set; }

        /// <summary>Gönderilmiş en yüksek uyarı (AiCreditAlertLevels); yüklemede sıfırlanır.</summary>
        public byte AlertLevel { get; set; }
        public DateTime UpdatedDate { get; set; }
    }
}
