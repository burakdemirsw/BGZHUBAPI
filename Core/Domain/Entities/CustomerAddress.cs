using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Müşteri adresi
    /// </summary>
    public class CustomerAddress : BaseEntity
    {
        public Guid CustomerId { get; set; }
        public Guid AddressTypeId { get; set; }
        public Guid CountryId { get; set; }
        public Guid CityId { get; set; }
        public Guid? DistrictId { get; set; }
        public string AddressLine { get; set; }
        public string? PostalCode { get; set; }
        public bool IsDefault { get; set; }
        public bool IsBlocked { get; set; }
        public virtual Customer Customer { get; set; }
        public virtual AddressType AddressType { get; set; }
        public virtual Country Country { get; set; }
        public virtual City City { get; set; }
        public virtual District? District { get; set; }
    }
}
