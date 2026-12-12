using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Soru &amp; Cevap bilgi kaynağı tipi: tüm şirketler için ortak liste, yalnız Sistem Yöneticisi yönetir.
    /// <see cref="Usage"/> kaydın AI'da nasıl kullanılacağını belirler: knowledge = mağaza bilgisi olarak mesaja,
    /// instruction = AI talimatının bölümü olarak talimata girer. Pasif tipin kayıtları AI'a verilmez.
    /// <see cref="IsSystem"/> tipler (Bilgi, AI Talimatı) silinmez, kullanımı değişmez, pasif yapılamaz.
    /// </summary>
    public class MarketplaceQuestionKnowledgeType : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        /// <summary>knowledge veya instruction (<c>MarketplaceQuestionKnowledgeUsages</c>).</summary>
        public string Usage { get; set; } = "knowledge";

        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsSystem { get; set; }
    }
}
