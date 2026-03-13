using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Application : BaseEntity
    {
        public string ApplicationDescription { get; set; }

        public virtual ICollection<ApplicationUser> ApplicationUsers { get; set; }
        public virtual ICollection<Item> Items { get; set; }
        public virtual ICollection<Notification> Notifications { get; set; }
        public virtual ICollection<UserCompany> UserCompanies { get; set; }
        public virtual ICollection<UserInvoice> UserInvoices { get; set; }
        public virtual ICollection<UserRequest> UserRequests { get; set; }
    }
}
