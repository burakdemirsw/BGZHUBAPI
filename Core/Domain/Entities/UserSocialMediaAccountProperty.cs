using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class UserSocialMediaAccountProperty : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid SocialMediaAccountId { get; set; }
        public string Key { get; set; }
        public string Value { get; set; }
        public bool IsBlocked { get; set; }

        public virtual User User { get; set; }
        public virtual SocialMediaAccount SocialMediaAccount { get; set; }
    }
}
