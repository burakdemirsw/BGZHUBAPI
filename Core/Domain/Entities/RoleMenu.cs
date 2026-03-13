using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class RoleMenu : BaseEntity
    {
        public Guid RoleId { get; set; }
        public Guid MenuId { get; set; }
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanUpdate { get; set; }
        public bool CanDelete { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Role Role { get; set; }
        public virtual Menu Menu { get; set; }
    }
}
