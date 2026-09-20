using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Conversation'a ait notlar.
    /// </summary>
    public class ConversationNote : BaseEntity
    {
        public Guid ConversationId { get; set; }
        public Guid UserId { get; set; }
        public Guid CompanyId { get; set; }
        public string NoteText { get; set; } = string.Empty;

        // Navigation
        public virtual Conversation? Conversation { get; set; }
        public virtual User? User { get; set; }
        public virtual Company Company { get; set; }
    }
}
