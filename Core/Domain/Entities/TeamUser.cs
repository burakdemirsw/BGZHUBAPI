using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class TeamUser : BaseEntity
    {
        public Guid TeamId { get; set; }
        public Guid UserId { get; set; }
        public Guid CompanyId { get; set; }
        public bool IsActive { get; set; }

        // Navigation
        public virtual Team Team { get; set; }
        public virtual User User { get; set; }
        public virtual Company Company { get; set; }
    }
}
