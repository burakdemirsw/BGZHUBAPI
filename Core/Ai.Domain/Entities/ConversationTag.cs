using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Conversation ve Tag arasındaki N:N ilişki tablosu.
    /// </summary>
    public class ConversationTag : BaseEntity
    {
        public Guid ConversationId { get; set; }
        public Guid TagId { get; set; }
        public Guid CompanyId { get; set; }

        // Navigation
        public virtual Conversation Conversation { get; set; }
        public virtual Tag Tag { get; set; }
        public virtual Company Company { get; set; }
    }
}
