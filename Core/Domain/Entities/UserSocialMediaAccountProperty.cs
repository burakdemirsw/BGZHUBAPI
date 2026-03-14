using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class UserSocialMediaAccountProperty : BaseEntity
    {
        public Guid UserSocialMediaAccountId { get; set; }
        public string Key { get; set; }
        public string Value { get; set; }
        public bool IsBlocked { get; set; }

        public virtual UserSocialMediaAccount UserSocialMediaAccount { get; set; }
    }
}
