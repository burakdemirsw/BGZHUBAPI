using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Sipariş
    /// </summary>
    public class Order : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid? CustomerId { get; set; }
        public Guid? CartId { get; set; }
        public Guid OrderStatusId { get; set; }
        public Guid PaymentTypeId { get; set; }
        public Guid AddressId { get; set; }

        public string OrderNo { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = "TRY";

        public decimal SubTotal { get; set; }
        public decimal DiscountTotal { get; set; }
        public decimal TaxTotal { get; set; }
        public decimal ShippingTotal { get; set; }
        public decimal GrandTotal { get; set; }

        public string? Note { get; set; }
        public bool IsCompleted { get; set; }

        public DateTime OrderDate { get; set; }
        public DateTime? ShippingDate { get; set; }
        public DateTime? DeliveryDate { get; set; }

        public bool IsBlocked { get; set; }

        // Navigation
        public virtual User? User { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual Cart? Cart { get; set; }
        public virtual OrderStatus? OrderStatus { get; set; }
        public virtual PaymentType? PaymentType { get; set; }
        public virtual CustomerAddress? Address { get; set; }
        public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
        public virtual ICollection<OrderPayment> OrderPayments { get; set; } = new List<OrderPayment>();
    }
}
