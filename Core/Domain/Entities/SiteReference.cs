#nullable enable

using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Ana sayfada (/home) logosuyla gösterilen referans firma (dbo.SiteReferences). Sistem Yöneticisi panelden yönetir;
    /// müşteri şirket kayıtlarından (Company) bağımsızdır.
    /// </summary>
    public class SiteReference : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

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
}
