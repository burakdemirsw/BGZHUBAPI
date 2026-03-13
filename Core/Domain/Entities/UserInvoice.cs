using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class UserInvoice : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid IntegrationId { get; set; }
        public Guid? UserCompanyId { get; set; }
        public Guid InvoiceTypeId { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string CompanyName { get; set; }
        public string TaxNumber { get; set; }
        public string TaxOffice { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public Guid CountryId { get; set; }
        public Guid CityId { get; set; }
        public Guid? DistrictId { get; set; }
        public string Address { get; set; }
        public string PostalCode { get; set; }
        public bool IsDefault { get; set; }
        public bool IsBlocked { get; set; }

        public virtual User User { get; set; }
        public virtual Integration Application { get; set; }
        public virtual UserCompany UserCompany { get; set; }
        public virtual InvoiceType InvoiceType { get; set; }
        public virtual Country Country { get; set; }
        public virtual City City { get; set; }
        public virtual District District { get; set; }
    }
}
