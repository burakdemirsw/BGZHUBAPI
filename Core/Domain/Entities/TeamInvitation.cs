using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class TeamInvitation : BaseEntity
    {
        public Guid TeamId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid InvitingUserId { get; set; }
        public Guid InvitedUserId { get; set; }
        public string? InvitationCode { get; set; }
        public byte Status { get; set; } // 1: Beklemede, 2: Kabul, 3: Red
        public DateTime? RespondedDate { get; set; }
        public DateTime? ExpiredDate { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Team Team { get; set; }
        public virtual Company Company { get; set; }
        public virtual User InvitingUser { get; set; }
        public virtual User InvitedUser { get; set; }
    }
}
