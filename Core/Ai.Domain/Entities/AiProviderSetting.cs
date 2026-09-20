using System;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Sağlayıcı bazlı ayar değeri (ör. api_key). Tanımı AiProviderSettingDefinition'dır.
    /// </summary>
    public class AiProviderSetting : BaseEntity
    {
        public Guid AiProviderId { get; set; }
        public Guid AiProviderSettingDefinitionId { get; set; }
        public string Value { get; set; } = string.Empty;

        public virtual AiProvider AiProvider { get; set; } = null!;
        public virtual AiProviderSettingDefinition AiProviderSettingDefinition { get; set; } = null!;
    }
}
