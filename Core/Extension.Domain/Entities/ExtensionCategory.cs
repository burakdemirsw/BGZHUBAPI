using System.Collections.Generic;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Extension kategorisi (pazaryeri, website, kargo, ERP, e-fatura ...).
    /// Kategori adı extension tanımında metin olarak tekrar edilmez; <see cref="ExtensionDefinition.CategoryCode"/>
    /// bu tablonun <see cref="Code"/> alanına FK verir, böylece kategori tek yerden yönetilir.
    /// </summary>
    public class ExtensionCategory : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? PhotoUrl { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ICollection<ExtensionDefinition> Extensions { get; set; } = [];
    }
}
