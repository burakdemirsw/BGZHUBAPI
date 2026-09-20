using System;
using System.Collections.Generic;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    public class ConversationMessageExtension : BaseEntity
    {
        public Guid MessageId { get; set; }
        public Guid ExtensionId { get; set; }
        public string MentionText { get; set; } = string.Empty;
        public int MentionOrder { get; set; }
        public int? StartIndex { get; set; }
        public int? Length { get; set; }
        public string SelectionSource { get; set; } = "Mention";
        public decimal? Confidence { get; set; }
        public bool IsPrimary { get; set; }

        public virtual Message Message { get; set; }
        public virtual ExtensionDefinition Extension { get; set; }
        public virtual ICollection<ConversationToolCall> ToolCalls { get; set; } = [];
    }
}
