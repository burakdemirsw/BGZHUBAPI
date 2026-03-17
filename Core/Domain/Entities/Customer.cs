using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Customer : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid SocialMediaAccountId { get; set; }
        public string? PlatformAccountId { get; set; }
        public byte Status { get; set; } // 1: Active, 2: Deleted
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual User? User { get; set; }
        public virtual SocialMediaAccount? SocialMediaAccount { get; set; }
        public virtual ICollection<CustomerSegment>? CustomerSegments { get; set; }
    }
}
