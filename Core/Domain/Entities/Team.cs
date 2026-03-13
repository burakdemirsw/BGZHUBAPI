using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Team : BaseEntity
    {
        public Guid CreatorId { get; set; }
        public string TeamName { get; set; }
        public string? ProfilePictureUrl { get; set; }
        public bool IsBlocked { get; set; }

        public virtual User Creator { get; set; }
        public virtual ICollection<TeamInvitation> TeamInvitations { get; set; }
        public virtual ICollection<TeamSetting> TeamSettings { get; set; }
    }
}
