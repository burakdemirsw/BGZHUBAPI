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
        public Guid? PromtTypeId { get; set; }
        public string PromptText { get; set; }
        public string? ShortDescription { get; set; }
        public int Order { get; set; }
        public bool IsFirst { get; set; }
        public Guid? UserId { get; set; }
        public Guid? CompanyId { get; set; }
        public Guid? IntegrationId { get; set; }

        public virtual User User { get; set; }
        public virtual Company Company { get; set; }
        public virtual Integration Integration { get; set; }
        public virtual ICollection<PromptAiAssistant> PromptAiAssistants { get; set; }
    }
}
