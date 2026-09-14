using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// AI asistan bilgi deposu - key-value formatında asistan konfigürasyonları.
    /// </summary>
    public class AiKnowledge : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid UserId { get; set; }
        public Guid AiAssistantId { get; set; }
        public Guid ExtensionId { get; set; }
        public Guid? AiKnowledgeTypeId { get; set; }
        public string Prop { get; set; } = null!;
        public string Value { get; set; } = null!;
        public string? ShortDescription { get; set; }

        // Navigation properties
        public virtual Company Company { get; set; } = null!;
        public virtual User User { get; set; } = null!;
        public virtual AiAssistant Assistant { get; set; } = null!;
        public virtual ExtensionDefinition Extension { get; set; } = null!;
        public virtual AiKnowledgeType? KnowledgeType { get; set; }
    }
}
