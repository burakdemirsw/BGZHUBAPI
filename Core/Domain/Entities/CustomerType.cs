using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Müşteri türü tanımı (Bireysel, Kurumsal vb.)
    /// </summary>
    public class CustomerType : BaseEntity
    {
        public string CustomerTypeCode { get; set; } = null!;
        public string? CustomerTypeDescription { get; set; }
        public bool IsActive { get; set; }

        // Navigation
        public virtual ICollection<Customer> Customers { get; set; } = [];
    }
}
