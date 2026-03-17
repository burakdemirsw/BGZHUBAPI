using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Conversation ve Tag arasındaki N:N ilişki tablosu.
    /// </summary>
    public class ConversationTag : BaseEntity
    {
        public Guid ConversationId { get; set; }
        public Guid TagId { get; set; }
        public virtual Conversation Conversation { get; set; }
        public virtual Tag Tag { get; set; }
    }
}
