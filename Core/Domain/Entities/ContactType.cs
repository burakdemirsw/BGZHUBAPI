using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// İletişim türü tanımı (Telefon, E-Posta, WhatsApp vb.)
    /// </summary>
    public class ContactType : BaseEntity
    {
        public string Name { get; set; }
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }
        public virtual ICollection<CustomerContact> CustomerContacts { get; set; }
    }
}
