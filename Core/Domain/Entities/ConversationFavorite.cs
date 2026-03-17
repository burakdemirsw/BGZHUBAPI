using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Kullanıcı bazlı konuşma favorileri
    /// </summary>
    public class ConversationFavorite : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid ConversationId { get; set; }

        // Navigation
        public virtual User? User { get; set; }
        public virtual Conversation? Conversation { get; set; }
    }
}
