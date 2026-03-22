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
        public Guid IntegrationUserId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid UserId { get; set; }
        public Guid CustomerId { get; set; }
        public Guid OrderStatusId { get; set; }
        public Guid? PaymentTypeId { get; set; }
        public Guid? AddressId { get; set; }
        public Guid ConversationId { get; set; }

        public string? IntegrationOrderNo { get; set; }
        public string? IntegrationOrderId { get; set; }
        public DateOnly OrderDate { get; set; }
        public TimeOnly OrderTime { get; set; }
        public string? Description { get; set; }
        public string CurrencyCode { get; set; } = "TRY";

        public bool IsCompleted { get; set; }
        public bool IsCancel { get; set; }
        public bool IsCreatedByAgent { get; set; }

        // Navigation
        public virtual IntegrationUser? IntegrationUser { get; set; }
        public virtual Company? Company { get; set; }
        public virtual User? User { get; set; }
        public virtual Customer? Customer { get; set; }
        public virtual OrderStatus? OrderStatus { get; set; }
        public virtual PaymentType? PaymentType { get; set; }
        public virtual CustomerAddress? Address { get; set; }
        public virtual Conversation Conversation { get; set; } = null!;
        public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
        public virtual ICollection<OrderPayment> OrderPayments { get; set; } = new List<OrderPayment>();
    }
}
