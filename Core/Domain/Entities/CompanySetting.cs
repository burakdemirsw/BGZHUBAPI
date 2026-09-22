using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Bir şirketin bir ayar tanımına verdiği değer (şirket + tanım başına tek satır). Değer, tanımdaki
    /// <see cref="CompanySettingDefinition.DataType"/>'a göre doğrulanmış ve normalize edilmiş metin olarak saklanır.
    /// </summary>
    public class CompanySetting : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid CompanySettingDefinitionId { get; set; }
        public string? Value { get; set; }

        // Navigation
        public virtual Company Company { get; set; } = null!;
        public virtual CompanySettingDefinition Definition { get; set; } = null!;
    }
}
