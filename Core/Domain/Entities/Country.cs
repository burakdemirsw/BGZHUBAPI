using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Country : BaseEntity
    {
        public string Name { get; set; }
        public string Code { get; set; }
        public string PhoneCode { get; set; }
        public bool IsBlocked { get; set; }

        public virtual ICollection<City> Cities { get; set; }
    }
}
