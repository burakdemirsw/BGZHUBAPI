using System;
using System.Collections.Generic;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Konuşma listesi tanımı (VIP, Takipte vb.)
    /// </summary>
    public class ConversationListDescription : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid CompanyId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ColorCode { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual User? User { get; set; }
        public virtual Company Company { get; set; }
        public virtual ICollection<ConversationList>? ConversationLists { get; set; }
    }
}
