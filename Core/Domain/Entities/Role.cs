using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Role : BaseEntity
    {
        public string RoleDescription { get; set; }

        public virtual ICollection<RoleUser> RoleUsers { get; set; }
        public virtual ICollection<RoleMenu> RoleMenus { get; set; }
    }
}
