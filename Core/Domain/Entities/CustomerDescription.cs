using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Müşteri açıklaması (çoklu dil desteği)
    /// </summary>
    public class CustomerDescription : BaseEntity
    {
        public Guid CustomerId { get; set; }
        public string LangCode { get; set; }
        public string FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Description { get; set; }
        public string? TaxNumber { get; set; }
        public string? TaxOfficeCode { get; set; }
        public bool IsIndividualCustomer { get; set; }
        public string? IdentityNumber { get; set; }
        public virtual Customer Customer { get; set; }
    }
}