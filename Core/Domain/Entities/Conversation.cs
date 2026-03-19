using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Conversation : BaseEntity
    {
        public Guid SocialMediaAccountId { get; set; }
        public Guid? CustomerId { get; set; }
        public Guid? LastMessageId { get; set; }
        public string CustomerPlatformAccountId { get; set; } = string.Empty;
        public string? CustomerPlatformUsername { get; set; }
        public string? CustomerPlatformName { get; set; }
        public DateTime? LastMessageDate { get; set; }
        public bool IsFavorite { get; set; }
        public bool IsBlocked { get; set; }
        public bool IsArchived { get; set; }
        public bool IsLocked { get; set; }

        // Navigation
        public virtual SocialMediaAccount? SocialMediaAccount { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual Message? LastMessage { get; set; }
        public virtual ICollection<Message>? Messages { get; set; }
    }
}
