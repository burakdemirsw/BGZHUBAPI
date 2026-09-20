using System.Collections.Generic;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Konuşma türü tanımı (SOCIAL_MEDIA, TEST vb.)
    /// </summary>
    public class ConversationType : BaseEntity
    {
        public string ConversationTypeCode { get; set; } = null!;
        public string? ConversationTypeDescription { get; set; }
        public bool IsActive { get; set; }

        // Navigation
        public virtual ICollection<Conversation> Conversations { get; set; } = [];
    }
}
