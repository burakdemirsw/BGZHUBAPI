using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class City : BaseEntity
    {
        public Guid CountryId { get; set; }
        public string Name { get; set; }
        public string Code { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Country Country { get; set; }
        public virtual ICollection<District> Districts { get; set; }
        public virtual ICollection<UserCompany> UserCompanies { get; set; }
        public virtual ICollection<UserInvoice> UserInvoices { get; set; }
    }
}
