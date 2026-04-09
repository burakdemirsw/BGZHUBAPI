using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class SocialMediaAccount : BaseEntity
    {
        public string Name { get; set; }
        public string PhotoUrl { get; set; } = string.Empty;
        public bool IsBlocked { get; set; }

        public virtual ICollection<UserSocialMediaAccount> UserSocialMediaAccounts { get; set; }
    }
}
