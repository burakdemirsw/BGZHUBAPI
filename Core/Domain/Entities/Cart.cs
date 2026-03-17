using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Alışveriş sepeti
    /// </summary>
    public class Cart : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid? CustomerId { get; set; }
        public string CurrencyCode { get; set; } = "TRY";
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual User? User { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
        public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
    }
}
