using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Ortak bilgi bankası tipi (dbo.KnowledgeBaseTypes): bütün AI uygulamaları ve şirketler için tek liste, yalnız Sistem
    /// Yöneticisi yönetir. <see cref="Usage"/> kaydın AI'da nasıl kullanılacağını belirler: knowledge = mağaza / iş bilgisi,
    /// instruction = AI'ın uyacağı talimat. <see cref="AppCode"/> boşsa tip bütün uygulamalarda seçilebilir.
    /// <see cref="IsSystem"/> tipler (Bilgi, Talimat) silinmez, kullanımı değişmez, pasif yapılamaz.
    /// </summary>
    public class KnowledgeBaseType : BaseEntity
    {
        /// <summary>Tipin geçerli olduğu uygulama (Applications.Code, ör. AI_CHAT); null ise bütün uygulamalar.</summary>
        public string? AppCode { get; set; }

        public string Name { get; set; } = string.Empty;

        /// <summary>knowledge | instruction</summary>
        public string Usage { get; set; } = "knowledge";

        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsSystem { get; set; }
    }
}
