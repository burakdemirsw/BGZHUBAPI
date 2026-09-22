using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Şirket ayar alanlarının grubu (Güvenlik, Mesajlaşma, Çalışma Saatleri ...). Tüm şirketler için ortaktır;
    /// <see cref="CompanySettingDefinition.CategoryCode"/> bu tablonun <see cref="Code"/> alanına FK verir,
    /// böylece panel ayarları kategori bazında gösterir ve kategori adı tanımlarda tekrar edilmez.
    /// </summary>
    public class CompanySettingCategory : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ICollection<CompanySettingDefinition> SettingDefinitions { get; set; } = [];
    }
}
