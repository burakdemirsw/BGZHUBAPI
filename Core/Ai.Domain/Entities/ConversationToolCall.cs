using System;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    public class ConversationToolCall : BaseEntity
    {
        public Guid ConversationMessageExtensionId { get; set; }
        public string ToolName { get; set; } = string.Empty;
        public string? RequestJson { get; set; }
        public string? ResponseJson { get; set; }
        public string Status { get; set; } = string.Empty;
        public int? LatencyMs { get; set; }
        public string? ErrorCode { get; set; }
        public string? ErrorMessage { get; set; }

        // ConversationMessageExtensionId FK'si korunur; navigation Extension.Domain tarafinda tanimlidir.
    }
}
