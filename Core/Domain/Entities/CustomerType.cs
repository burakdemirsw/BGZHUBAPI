using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Müşteri türü tanımı.
    /// </summary>
    public class CustomerType : BaseEntity
    {
        public string Name { get; set; }
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }
        public virtual ICollection<Customer> Customers { get; set; }
    }
}
