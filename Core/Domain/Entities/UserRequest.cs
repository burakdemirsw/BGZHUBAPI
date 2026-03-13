using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class UserRequest : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid UserId { get; set; }
        public Guid? AssignedUserId { get; set; }
        public Guid CategoryId { get; set; }
        public Guid StatusId { get; set; }
        public Guid PriorityId { get; set; }
        public string RequestNo { get; set; }
        public string Subject { get; set; }
        public string Description { get; set; }
        public DateTime? ClosedDate { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Integration Application { get; set; }
        public virtual User User { get; set; }
        public virtual User AssignedUser { get; set; }
        public virtual RequestCategory Category { get; set; }
        public virtual RequestStatus Status { get; set; }
        public virtual RequestPriority Priority { get; set; }
        public virtual ICollection<UserRequestMessage> Messages { get; set; }
    }
}
