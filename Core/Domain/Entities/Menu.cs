using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Menu : BaseEntity
    {
        public Guid? ParentId { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Url { get; set; }
        public string Icon { get; set; }
        public string? ColorCode { get; set; }
        public int OrderIndex { get; set; }
        public bool IsBlocked { get; set; }
        public bool IsInvisible { get; set; }
        public bool IsTitle { get; set; }

        public virtual Menu Parent { get; set; }
        public virtual ICollection<Menu> Children { get; set; }
        public virtual ICollection<RoleMenu> RoleMenus { get; set; }
    }
}
