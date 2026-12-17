#nullable enable

using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Herkese açık sayfalarda logosuyla gösterilen firma (dbo.SiteReferences): referans firma ya da iş ortağı
    /// (<see cref="Kind"/>). Sistem Yöneticisi panelden yönetir; müşteri şirket kayıtlarından (Company) bağımsızdır.
    /// </summary>
    public class SiteReference : BaseEntity
    {
        /// <summary><see cref="SiteReferenceKinds"/>: referanslar Referanslar sayfasında, iş ortakları ana sayfanın girişinde görünür.</summary>
        public string Kind { get; set; } = SiteReferenceKinds.Reference;

        public string Name { get; set; } = string.Empty;

        /// <summary>İş ortağında logonun yanındaki yazı (örn. "Çözüm Ortağı", "Meta Business Partner"); referansta boştur.</summary>
        public string? PartnerTitle { get; set; }

        /// <summary><see cref="PartnerTitle"/>'ın İngilizcesi; boşsa İngilizce sayfada da Türkçesi görünür.</summary>
        public string? PartnerTitleEn { get; set; }

        /// <summary>Firmanın sitesi (http / https); boşsa logo bağlantısız gösterilir.</summary>
        public string? SiteUrl { get; set; }

        /// <summary>Logonun adresi (https); boşsa firmanın adı yazıyla gösterilir.</summary>
        public string? LogoUrl { get; set; }

        /// <summary>Logo beyaz / açık renkli mi: öyleyse ana sayfada koyu zeminde gösterilir.</summary>
        public bool IsLogoLight { get; set; }

        /// <summary>Ana sayfadaki sıra (1'den başlar).</summary>
        public int OrderIndex { get; set; }

        public bool IsActive { get; set; } = true;
    }

    /// <summary><see cref="SiteReference.Kind"/> değerleri; sıra ve ad tekliği tür içindedir.</summary>
    public static class SiteReferenceKinds
    {
        public const string Reference = "reference";
        public const string Partner = "partner";

        public static readonly string[] All = [Reference, Partner];
    }
}
