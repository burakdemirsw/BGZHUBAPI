using System;
using System.Collections.Generic;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Bir modelin hangi ayarları (temperature, top_p...) aldığını ve panelde nasıl gösterileceğini tanımlar.
    /// </summary>
    public class AiModelSettingDefinition : BaseEntity
    {
        public Guid AiModelId { get; set; }
        public string Key { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string InputType { get; set; } = "text";
        public bool IsRequired { get; set; }
        public string? Placeholder { get; set; }
        public string? DefaultValue { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual AiModel AiModel { get; set; } = null!;
        public virtual ICollection<AiModelSetting> AiModelSettings { get; set; } = [];
    }
}
