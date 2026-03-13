using System;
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

        public virtual SocialMediaAccount SocialMediaAccount { get; set; }
        public virtual Customer Customer { get; set; }
        public virtual User User { get; set; }
    }
}
