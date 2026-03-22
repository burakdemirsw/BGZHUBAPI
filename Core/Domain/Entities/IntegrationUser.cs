using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class IntegrationUser : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid UserId { get; set; }
        public Guid? CompanyId { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual Integration Integration { get; set; }
        public virtual User User { get; set; }
        public virtual Company? Company { get; set; }
        public virtual ICollection<IntegrationProperty> IntegrationProperties { get; set; } = [];
        public virtual ICollection<UserIntegrationUserSocialMediaAccount> UserIntegrationUserSocialMediaAccounts { get; set; } = [];
    }
}
