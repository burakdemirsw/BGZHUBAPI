using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Müşteri iletişim bilgisi
    /// </summary>
    public class CustomerContact : BaseEntity
    {
        public Guid CustomerId { get; set; }
        public Guid ContactTypeId { get; set; }
        public string Value { get; set; }
        public bool IsDefault { get; set; }
        public bool IsBlocked { get; set; }
        public virtual Customer Customer { get; set; }
        public virtual ContactType ContactType { get; set; }
    }
}
