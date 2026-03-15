using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// AI Asistan'a ait prompt tanımı.
    /// </summary>
    public class Prompt : BaseEntity
    {
        public Guid AiAssistantId { get; set; }
        public int Order { get; set; }
        public bool IsFirst { get; set; }
        public virtual AiAssistant AiAssistant { get; set; }
    }
}
