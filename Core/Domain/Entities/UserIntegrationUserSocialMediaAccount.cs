using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// IntegrationUser, UserSocialMediaAccount ve User arasındaki ilişki tablosu.
    /// </summary>
    public class UserIntegrationUserSocialMediaAccount : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid IntegrationUserId { get; set; }
        public Guid UserSocialMediaAccountId { get; set; }
        public Guid UserId { get; set; }

        public virtual Company Company { get; set; }
        public virtual IntegrationUser IntegrationUser { get; set; }
        public virtual UserSocialMediaAccount UserSocialMediaAccount { get; set; }
        public virtual User User { get; set; }
    }
}
