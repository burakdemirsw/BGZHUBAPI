using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Adres türü tanımı (Fatura, Teslimat, Ev, İş vb.)
    /// </summary>
    public class AddressType : BaseEntity
    {
        public string Name { get; set; }
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }
        public virtual ICollection<CustomerAddress> CustomerAddresses { get; set; }
    }
}
