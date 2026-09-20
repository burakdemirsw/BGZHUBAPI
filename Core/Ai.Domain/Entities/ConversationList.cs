using System;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Konuşma-Liste ilişkisi (N:N cross table)
    /// </summary>
    public class ConversationList : BaseEntity
    {
        public Guid ConversationId { get; set; }
        public Guid ListId { get; set; }

        // Navigation
        public virtual Conversation? Conversation { get; set; }
        public virtual ConversationListDescription? ListDescription { get; set; }
    }
}
