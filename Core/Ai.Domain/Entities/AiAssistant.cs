using System;
using System.Collections.Generic;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    public class AiAssistant : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid CompanyId { get; set; }
        public string Name { get; set; }
        public int Order { get; set; }
        public Guid AiProviderId { get; set; }
        public bool IsBlocked { get; set; }
        public Guid AiModelId { get; set; }
        public virtual User User { get; set; }
        public virtual Company Company { get; set; }
        public virtual AiProvider AiProvider { get; set; }
        public virtual AiModel AiModel { get; set; }
        public virtual ICollection<AiKnowledge> AiKnowledges { get; set; }
        public virtual ICollection<AiMessage> AiMessages { get; set; }
        public virtual ICollection<PromptAiAssistant> PromptAiAssistants { get; set; }
    }
}
