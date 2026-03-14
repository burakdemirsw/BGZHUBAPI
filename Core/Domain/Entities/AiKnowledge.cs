using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AiKnowledge : BaseEntity
    {
        public Guid AiAssistantId { get; set; }
        public string Prop { get; set; }
        public string Value { get; set; }
        public virtual AiAssistant Assistant { get; set; }
    }
}
