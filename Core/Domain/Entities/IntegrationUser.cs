using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class IntegrationUser : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid UserId { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Integration Integration { get; set; }
        public virtual User User { get; set; }
    }
}
