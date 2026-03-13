using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class TeamSetting : BaseEntity
    {
        public Guid TeamId { get; set; }
        public string Prop { get; set; }
        public string Value { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Team Team { get; set; }
    }
}
