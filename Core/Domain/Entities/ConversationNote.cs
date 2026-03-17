using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Conversation ve Note arasındaki N:N ilişki tablosu.
    /// </summary>
    public class ConversationNote : BaseEntity
    {
        public Guid ConversationId { get; set; }
        public Guid NoteId { get; set; }
        public virtual Conversation Conversation { get; set; }
        public virtual Note Note { get; set; }
    }
}
