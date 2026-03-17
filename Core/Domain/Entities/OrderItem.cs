using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Sipariş kalemi
    /// </summary>
    public class OrderItem : BaseEntity
    {
        public Guid OrderId { get; set; }
        public Guid ProductId { get; set; }

        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal DiscountRate { get; set; }
        public decimal DiscountTotal { get; set; }
        public decimal TaxRate { get; set; }
        public decimal TaxTotal { get; set; }
        public decimal TotalPrice { get; set; }

        public bool IsBlocked { get; set; }

        // Navigation
        public virtual Order? Order { get; set; }
        public virtual Product? Product { get; set; }
    }
}
