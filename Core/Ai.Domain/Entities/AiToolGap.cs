using System;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI chat'te tool'ların kullanıcı talebini karşılayamadığı bir durum kaydı (tüm extension'lar için).
    /// </summary>
    public class AiToolGap : BaseEntity
    {
        public Guid AiToolGapReasonId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid? ExtensionId { get; set; }
        public Guid ConversationId { get; set; }
        public Guid UserMessageId { get; set; }
        public Guid? UserId { get; set; }
        public Guid? AssistantId { get; set; }
        public string RequestText { get; set; } = string.Empty;
        public string? ToolName { get; set; }
        public string? ToolArgumentsJson { get; set; }
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Türe özgü ayrıntılar (ör. eşleşen kategoriler, aday tool'lar, çalışan tool listesi).
        /// </summary>
        public string? ContextJson { get; set; }

        public bool IsResolved { get; set; }
        public DateTime? ResolvedDate { get; set; }
        public string? ResolutionNote { get; set; }

        public virtual AiToolGapReason AiToolGapReason { get; set; } = null!;
        // ExtensionId FK'si korunur; ExtensionDefinition navigation'i Extension.Domain'de oldugu icin burada tanimlanmaz.
    }
}
