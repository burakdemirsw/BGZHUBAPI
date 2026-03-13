using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class IntegrationProperty : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid UserId { get; set; }
        public string Key { get; set; }
        public string Value { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Integration Integration { get; set; }
        public virtual User User { get; set; }
    }
}
