using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AiMessage : BaseEntity
    {
        public Guid ApplicationId { get; set; }
        public Guid UserId { get; set; }
        public Guid? AssistantId { get; set; }
        public Guid ConversationId { get; set; }
        public string Role { get; set; } // system, assistant, user, function_call, function_call_output
        public string MessageContent { get; set; }
        public string? ToolCallId { get; set; }
        public string? ToolName { get; set; }
        public string? ToolArgs { get; set; }
        public string Model { get; set; }
        public string? ResponseId { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public int? TotalTokens { get; set; }
        public decimal? CostUsd { get; set; }
        public string? Source { get; set; }
        public bool IsRead { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Application Application { get; set; }
        public virtual User User { get; set; }
        public virtual AiAssistant Assistant { get; set; }
    }
}
