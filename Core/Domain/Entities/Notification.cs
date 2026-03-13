using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Notification : BaseEntity
    {
        public Guid ApplicationId { get; set; }
        public Guid NotificationTypeId { get; set; }
        public Guid UserId { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public bool IsRead { get; set; }
        public bool IsBlocked { get; set; }
        public DateTime? SentDate { get; set; }
        public DateTime? ReadDate { get; set; }

        public virtual Application Application { get; set; }
        public virtual NotificationType NotificationType { get; set; }
        public virtual User User { get; set; }
    }
}
