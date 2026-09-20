using System;
using System.Collections.Generic;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    public class AiModel : BaseEntity
    {
        public Guid AiProviderId { get; set; }
        public int PriorityOrder { get; set; }
        public string Name { get; set; }
        public string ModelCode { get; set; }
        public int? ContextWindow { get; set; }
        public bool IsBlocked { get; set; }
        public virtual AiProvider AiProvider { get; set; }
        public virtual ICollection<AiModelSettingDefinition> AiModelSettingDefinitions { get; set; }
        public virtual ICollection<AiModelSetting> AiModelSettings { get; set; }
    }
}
