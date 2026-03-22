using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class District : BaseEntity
    {
        public Guid CityId { get; set; }
        public string Name { get; set; }
        public bool IsBlocked { get; set; }

        public virtual City City { get; set; }
        public virtual ICollection<Neighbourhood> Neighbourhoods { get; set; }
        public virtual ICollection<UserCompany> UserCompanies { get; set; }
        public virtual ICollection<UserInvoice> UserInvoices { get; set; }
    }
}
