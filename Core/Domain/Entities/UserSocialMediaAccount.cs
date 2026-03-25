using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class UserSocialMediaAccount : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid UserId { get; set; }
        public Guid SocialMediaAccountId { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Company Company { get; set; }
        public virtual User User { get; set; }
        public virtual SocialMediaAccount SocialMediaAccount { get; set; }
        public virtual ICollection<UserSocialMediaAccountProperty> UserSocialMediaAccountProperties { get; set; }
        public virtual ICollection<UserIntegrationUserSocialMediaAccount> UserIntegrationUserSocialMediaAccounts { get; set; } = [];
    }
}
