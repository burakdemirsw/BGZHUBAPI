using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Ödeme durumu (Ödeme Bekleniyor, Ödendi, Ýade Edildi, vb.)
    /// </summary>
    public class PaymentStatus : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual ICollection<OrderPayment> OrderPayments { get; set; } = new List<OrderPayment>();
    }
}
