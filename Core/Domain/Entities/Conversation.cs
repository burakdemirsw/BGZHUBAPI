using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Conversation : BaseEntity
    {
        public Guid SocialMediaAccountId { get; set; }
        public Guid? CustomerId { get; set; }
        public Guid? UserId { get; set; }
        public string? PlatformAccountId { get; set; }
        public string? CustomerAccountId { get; set; }
        public Guid? LastMessageId { get; set; }
        public DateTime LastMessageDate { get; set; }
        public bool IsRead { get; set; }
        public bool IsBlocked { get; set; }
        public bool? IsArchived { get; set; }
        public bool? IsLocked { get; set; }

        // Navigation
        public virtual SocialMediaAccount? SocialMediaAccount { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual User? User { get; set; }
        public virtual ICollection<ConversationSegment>? ConversationSegments { get; set; }
    }
}
