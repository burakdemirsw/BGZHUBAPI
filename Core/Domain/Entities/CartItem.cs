using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Sepet kalemi
    /// </summary>
    public class CartItem : BaseEntity
    {
        public Guid CartId { get; set; }
        public Guid ProductId { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual Cart? Cart { get; set; }
        public virtual Product? Product { get; set; }
    }
}
