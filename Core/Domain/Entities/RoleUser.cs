using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class RoleUser : BaseEntity
    {
        public Guid RoleId { get; set; }
        public Guid UserId { get; set; }

        public virtual Role Role { get; set; }
        public virtual User User { get; set; }
    }
}
