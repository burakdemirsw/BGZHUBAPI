using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI mesaj kaydı - OpenAI API çağrılarının loglanması için.
    /// </summary>
    public class AiMessage : BaseEntity
    {
        public Guid? MessageId { get; set; }
        public Guid? AssistantId { get; set; }
        public Guid ConversationId { get; set; }
        public string Role { get; set; }
        public string? MessageText { get; set; }
        public string? ToolName { get; set; }
        public string? ToolArgs { get; set; }
        public string? ResponseId { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public int? TotalTokens { get; set; }
        public decimal? CostUsd { get; set; }
        public string? Source { get; set; }

        public virtual Message Message { get; set; }
        public virtual AiAssistant Assistant { get; set; }
        public virtual Conversation Conversation { get; set; }
    }
}
