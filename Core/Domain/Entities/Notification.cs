using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Notification : BaseEntity
    {
        public Guid NotificationTypeId { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public bool IsBlocked { get; set; }

        public virtual NotificationType NotificationType { get; set; }
        public virtual ICollection<NotificationUser> NotificationUsers { get; set; }
    }
}
