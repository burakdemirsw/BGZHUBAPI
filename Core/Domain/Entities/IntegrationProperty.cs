using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class IntegrationProperty : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid? IntegrationUserId { get; set; }
        public Guid CompanyId { get; set; }
        public string Key { get; set; }
        public string Value { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual User User { get; set; }
        public virtual IntegrationUser? IntegrationUser { get; set; }
        public virtual Company Company { get; set; }
    }
}
