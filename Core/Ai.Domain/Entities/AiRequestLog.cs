using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI API istek logları - OpenAI ve diğer AI servislerine yapılan HTTP isteklerinin kaydı.
    /// </summary>
    public class AiRequestLog : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid? UserId { get; set; }
        public Guid? ConversationId { get; set; }
        public Guid? AssistantId { get; set; }
        public string? Endpoint { get; set; }
        public string? Model { get; set; }
        public string? RequestBody { get; set; }
        public string? ResponseBody { get; set; }
        public int? StatusCode { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public int? TotalTokens { get; set; }
        public decimal? CostUsd { get; set; }
        public long? DurationMs { get; set; }

        // Navigation properties
        public virtual Company Company { get; set; } = null!;
        public virtual User? User { get; set; }
        public virtual Conversation? Conversation { get; set; }
        public virtual AiAssistant? Assistant { get; set; }
    }
}
