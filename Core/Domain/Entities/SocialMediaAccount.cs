using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class SocialMediaAccount : BaseEntity
    {
        public Guid UserId { get; set; }
        public string Name { get; set; }
        public bool IsBlocked { get; set; }

        public virtual User User { get; set; }
        public virtual ICollection<SocialMediaAccountDescription> SocialMediaAccountDescriptions { get; set; }
        public virtual ICollection<SocialMediaAccountProperty> SocialMediaAccountProperties { get; set; }
    }
}
