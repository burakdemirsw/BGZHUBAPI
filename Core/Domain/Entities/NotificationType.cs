using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class NotificationType : BaseEntity
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsBlocked { get; set; }

        public virtual ICollection<Notification> Notifications { get; set; }
    }
}
