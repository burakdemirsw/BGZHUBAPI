using System;

namespace Domain.Entities
{
    /// <summary>AI kredisinin kuralları (dbo.AiCreditSettings, tek satır; Paketler > Kredi Ayarları).</summary>
    public class AiCreditSetting
    {
        public const int SingleId = 1;
        public const string DefaultProductCode = "AI-KREDI";

        public int Id { get; set; } = SingleId;

        /// <summary>AI kredisinin ürün kodu; lisans kodları gibi sepette ve ödemede yazar.</summary>
        public string ProductCode { get; set; } = DefaultProductCode;

        /// <summary>Yüklenen tutarın (KDV hariç) kâr payı; kalanı dolara çevrilip krediye dönüşür.</summary>
        public decimal MarginPercent { get; set; } = 50;

        /// <summary>1 dolarlık AI maliyeti kaç kredi. Bakiyeler dolar tutulur; bu sayı yalnız gösterimi değiştirir.</summary>
        public decimal CreditsPerUsd { get; set; } = 10;

        /// <summary>Bir yüklemede seçilebilecek en az / en çok tutar (USD, KDV hariç).</summary>
        public decimal MinLoadUsd { get; set; } = 5;
        public decimal MaxLoadUsd { get; set; } = 1_000;

        /// <summary>Abonelik ve Kredi'deki hazır tutarlar (USD), virgülle (ör. "10,25,50").</summary>
        public string PresetUsdAmounts { get; set; } = "10,25,50,100";

        /// <summary>Kredinin bu yüzdesi kalınca "azalıyor" uyarısı gider.</summary>
        public int LowCreditPercent { get; set; } = 20;

        /// <summary>Bir AI cevabının ortalama maliyeti (USD); müşteriye "yaklaşık kaç cevap" yazmak için.</summary>
        public decimal AnswerCostUsd { get; set; } = 0.0045m;

        /// <summary>
        /// Hiç lisansı olmamış ve kredi yüklenmemiş (cüzdanı olmayan) şirkette AI çalışsın mı. Açıkken o şirketin AI'ı ücretsizdir;
        /// kapalı başlar.
        /// </summary>
        public bool AllowWithoutPlan { get; set; }

        public Guid? UpdatedUserId { get; set; }
        public DateTime UpdatedDate { get; set; }
    }
}
