using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Integration, SocialMediaAccount ve User arasındaki ilişki tablosu.
    /// </summary>
    public class IntegrationSocialMediaAccount : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid SocialMediaAccountId { get; set; }
        public Guid UserId { get; set; }
        public virtual Integration Integration { get; set; }
        public virtual SocialMediaAccount SocialMediaAccount { get; set; }
        public virtual User User { get; set; }
    }
}
