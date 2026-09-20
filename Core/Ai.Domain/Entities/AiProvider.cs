using System;
using System.Collections.Generic;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    public class AiProvider : BaseEntity
    {
        public string FirmDescription { get; set; }
        public string? PhotoUrl { get; set; }
        public bool IsBlocked { get; set; }
        public virtual ICollection<AiModel> AiModels { get; set; }
        public virtual ICollection<AiProviderSettingDefinition> AiProviderSettingDefinitions { get; set; }
        public virtual ICollection<AiProviderSetting> AiProviderSettings { get; set; }
        public virtual ICollection<AiAssistant> AiAssistants { get; set; }
    }
}
