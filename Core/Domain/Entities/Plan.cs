using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Satılan lisans: tek uygulama ya da birden çok uygulama birlikte (PlanApps). Şirketin aynı anda birden çok lisansı
    /// olabilir. Limitlerde 0 = sınırsız.
    /// </summary>
    public class Plan : BaseEntity
    {
        /// <summary>Ürün kodu (ör. LIS-SMS): sepette, ödemede ve muhasebede lisans bu kodla tanınır. Tekildir.</summary>
        public string? Code { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal PriceMonthly { get; set; }
        public decimal PriceYearly { get; set; }
        public string CurrencyCode { get; set; } = "USD";
        /// <summary>Artık kullanılmaz; kolon zorunlu olduğu için durur.</summary>
        public int MaxMessageCount { get; set; }

        /// <summary>
        /// Artık kullanılmaz, 0 tutulur: lisansla AI kredisi gelmez, deneme de kredisiz başlar; kredi ayrı satılır (kullanıcı
        /// kararı, 2026-12-16). Kolon zorunlu olduğu için durur.
        /// </summary>
        public decimal MonthlyAiCreditUsd { get; set; }

        /// <summary>Artık kullanılmaz (lisansla kredi gelmez, sınırsız AI de yok); kolon zorunlu olduğu için durur.</summary>
        public bool IsAiCreditUnlimited { get; set; }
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

        /// <summary>
        /// Ücretsiz lisans: aylık ve yıllık fiyatı 0 (deneme ve "Teklif alın" değil). Satın alınmaz; aktifse uygulamaları bütün
        /// şirketlerde lisanssız açıktır (<c>IFreeAppService</c>). Kolon değildir, fiyattan çıkar.
        /// </summary>
        public bool IsFree => !IsTrial && !IsCustomPrice && PriceMonthly == 0 && PriceYearly == 0;

        // Navigation
        public virtual ICollection<Subscription> Subscriptions { get; set; } = [];
        public virtual ICollection<PlanApp> PlanApps { get; set; } = [];
    }
}
