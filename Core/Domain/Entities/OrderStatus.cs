using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Sipariş durumu (Beklemede, Onaylandı, Kargoya Verildi, vb.)
    /// </summary>
    public class OrderStatus : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
    }
}
