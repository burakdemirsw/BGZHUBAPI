using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Prompt tanımı. AiAssistant'larla PromptAiAssistants üzerinden ilişkilendirilir.
    /// </summary>
    public class Prompt : BaseEntity
    {
        public string PromptText { get; set; }
        public int Order { get; set; }
        public bool IsFirst { get; set; }
        public virtual ICollection<PromptAiAssistant> PromptAiAssistants { get; set; }
    }
}
