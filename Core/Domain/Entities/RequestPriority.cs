using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class RequestPriority : BaseEntity
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsDefault { get; set; }
        public bool IsBlocked { get; set; }

        public virtual ICollection<UserRequest> UserRequests { get; set; }
    }
}
