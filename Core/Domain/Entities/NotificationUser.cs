using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class NotificationUser : BaseEntity
    {
        public Guid NotificationId { get; set; }
        public Guid UserId { get; set; }
        public bool IsRead { get; set; }
        public DateTime? ReadDate { get; set; }
        public DateTime? SentDate { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Notification Notification { get; set; }
        public virtual User User { get; set; }
    }
}
