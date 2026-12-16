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

        /// <summary>Bir yüklemede girilebilecek en az / en çok TL (KDV hariç).</summary>
        public decimal MinLoadAmount { get; set; } = 250;
        public decimal MaxLoadAmount { get; set; } = 50_000;

        /// <summary>Abonelik ve Kredi'deki hazır tutarlar, virgülle (ör. "500,1000,2500").</summary>
        public string PresetAmounts { get; set; } = "500,1000,2500,5000";

        /// <summary>Kredinin bu yüzdesi kalınca "azalıyor" uyarısı gider.</summary>
        public int LowCreditPercent { get; set; } = 20;

        /// <summary>Bir AI cevabının ortalama maliyeti (USD); müşteriye "yaklaşık kaç cevap" yazmak için.</summary>
        public decimal AnswerCostUsd { get; set; } = 0.0025m;

        /// <summary>Hiç paketi olmamış şirkette AI çalışsın mı (mevcut müşterilere paket atanana kadar açık kalır).</summary>
        public bool AllowWithoutPlan { get; set; } = true;

        public Guid? UpdatedUserId { get; set; }
        public DateTime UpdatedDate { get; set; }
    }
}
