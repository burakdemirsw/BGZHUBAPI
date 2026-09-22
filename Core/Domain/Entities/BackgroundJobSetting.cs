using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Arka plan işi parametresinin değeri. Anahtar, tip ve sınırlar <see cref="BackgroundJobSettingDefinition"/>'dadır;
    /// tanım başına tek değer satırı olur. Değer boşsa tanımın varsayılanı geçerlidir.
    /// </summary>
    public class BackgroundJobSetting : BaseEntity
    {
        public Guid SettingDefinitionId { get; set; }
        public string? Value { get; set; }

        public virtual BackgroundJobSettingDefinition SettingDefinition { get; set; } = null!;
    }
}
