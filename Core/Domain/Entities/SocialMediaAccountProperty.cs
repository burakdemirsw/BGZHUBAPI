using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class SocialMediaAccountProperty : BaseEntity
    {
        public Guid SocialMediaAccountId { get; set; }
        public string Key { get; set; }
        public string Value { get; set; }
        public bool IsBlocked { get; set; }

        public virtual SocialMediaAccount SocialMediaAccount { get; set; }
    }
}
