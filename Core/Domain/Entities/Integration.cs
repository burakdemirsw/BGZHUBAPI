using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Integration : BaseEntity
    {
        public string IntegrationDescription { get; set; }
        public string? PhotoUrl { get; set; }
        public Guid? IntegrationTypeId { get; set; }
        public virtual IntegrationType IntegrationType { get; set; }
        public virtual ICollection<IntegrationUser> IntegrationUsers { get; set; }
        public virtual ICollection<IntegrationConnection> IntegrationConnections { get; set; }
        public virtual ICollection<Item> Items { get; set; }
        public virtual ICollection<Notification> Notifications { get; set; }
        public virtual ICollection<UserCompany> UserCompanies { get; set; }
        public virtual ICollection<UserInvoice> UserInvoices { get; set; }
    }
}
