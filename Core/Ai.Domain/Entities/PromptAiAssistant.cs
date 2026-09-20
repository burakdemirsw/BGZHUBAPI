using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Prompt ve AiAssistant arasındaki many-to-many ilişki tablosu.
    /// </summary>
    public class PromptAiAssistant : BaseEntity
    {
        public Guid PromptId { get; set; }
        public Guid AiAssistantId { get; set; }
        public int Order { get; set; }
        public bool IsFirst { get; set; }
        public Guid? UserId { get; set; }
        public Guid? CompanyId { get; set; }

        public virtual Prompt Prompt { get; set; }
        public virtual AiAssistant AiAssistant { get; set; }
        public virtual User User { get; set; }
        public virtual Company Company { get; set; }
    }
}
