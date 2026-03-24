using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class RegisterInvitation : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid InvitedByUserId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public bool IsUsed { get; set; }
        public DateTime? UsedDate { get; set; }
        public DateTime ExpiredDate { get; set; }
        public bool IsActive { get; set; }
        public Guid? RoleId { get; set; }
        public Guid? TeamId { get; set; }

        // Navigation
        public virtual Company Company { get; set; } = null!;
        public virtual User InvitedByUser { get; set; } = null!;
        public virtual Role? Role { get; set; }
        public virtual Team? Team { get; set; }
    }
}
