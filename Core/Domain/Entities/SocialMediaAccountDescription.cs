using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class SocialMediaAccountDescription : BaseEntity
    {
        public Guid SocialMediaAccountId { get; set; }
        public string LangCode { get; set; }
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }

        public virtual SocialMediaAccount SocialMediaAccount { get; set; }
    }
}
