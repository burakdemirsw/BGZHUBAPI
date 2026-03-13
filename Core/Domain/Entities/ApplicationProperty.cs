using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class ApplicationProperty : BaseEntity
    {
        public Guid ApplicationId { get; set; }
        public Guid UserId { get; set; }
        public string Key { get; set; }
        public string Value { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Application Application { get; set; }
        public virtual User User { get; set; }
    }
}
