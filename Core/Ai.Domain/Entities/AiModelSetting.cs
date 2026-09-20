using System;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Model bazlı ayar değeri (ör. temperature). Tanımı AiModelSettingDefinition'dır.
    /// </summary>
    public class AiModelSetting : BaseEntity
    {
        public Guid AiModelId { get; set; }
        public Guid AiModelSettingDefinitionId { get; set; }
        public string Value { get; set; } = string.Empty;

        public virtual AiModel AiModel { get; set; } = null!;
        public virtual AiModelSettingDefinition AiModelSettingDefinition { get; set; } = null!;
    }
}
