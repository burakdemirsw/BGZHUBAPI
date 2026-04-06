using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Customer : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid SocialMediaAccountId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid CustomerTypeId { get; set; }
        public string PlatformAccountId { get; set; } = string.Empty;
        public string PlatformUsername { get; set; } = string.Empty;
        public string PlatformName { get; set; } = string.Empty;
        public byte Status { get; set; } // 1: Active, 2: Deleted
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual User? User { get; set; }
        public virtual SocialMediaAccount? SocialMediaAccount { get; set; }
        public virtual Company Company { get; set; }
        public virtual CustomerType? CustomerType { get; set; }
        public virtual ICollection<CustomerContact> Contacts { get; set; } = [];
        public virtual ICollection<CustomerDescription> Descriptions { get; set; } = [];
        public virtual ICollection<CustomerAddress> Addresses { get; set; } = [];
    }
}
