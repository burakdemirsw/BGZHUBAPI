using System.Collections.Generic;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Extension ayar alanlarının grubu (Bağlantı Bilgileri, Otomasyon ...). Tüm extension'lar için ortaktır;
    /// <see cref="ExtensionSettingDefinition.CategoryCode"/> bu tablonun <see cref="Code"/> alanına FK verir,
    /// böylece panel ayarları kategori bazında gösterir ve kategori adı tanımlarda tekrar edilmez.
    /// </summary>
    public class ExtensionSettingCategory : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ICollection<ExtensionSettingDefinition> SettingDefinitions { get; set; } = [];
    }
}
