using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class SocialMediaAccount : BaseEntity
    {
        public string Name { get; set; }
        public bool IsBlocked { get; set; }

        public virtual ICollection<UserSocialMediaAccount> UserSocialMediaAccounts { get; set; }
        public virtual ICollection<SocialMediaAccountDescription> SocialMediaAccountDescriptions { get; set; }
        public virtual ICollection<UserSocialMediaAccountProperty> UserSocialMediaAccountProperties { get; set; }
    }
}
