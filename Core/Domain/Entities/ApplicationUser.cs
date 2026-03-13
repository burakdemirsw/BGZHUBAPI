using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class ApplicationUser : BaseEntity
    {
        public Guid ApplicationId { get; set; }
        public Guid UserId { get; set; }
        public string Attribute_1 { get; set; }
        public string Attribute_2 { get; set; }
        public string Attribute_3 { get; set; }
        public string Attribute_4 { get; set; }
        public string Attribute_5 { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Application Application { get; set; }
        public virtual User User { get; set; }
    }
}
