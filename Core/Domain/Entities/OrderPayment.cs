using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Sipariþ ödemesi
    /// </summary>
    public class OrderPayment : BaseEntity
    {
        public Guid OrderId { get; set; }
        public Guid PaymentTypeId { get; set; }
        public Guid PaymentStatusId { get; set; }
        
        public decimal Amount { get; set; }
        public string CurrencyCode { get; set; } = "TRY";
        public string? ReferenceNo { get; set; }
        public string? Note { get; set; }
        public DateTime PaymentDate { get; set; }
        
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual Order? Order { get; set; }
        public virtual PaymentType? PaymentType { get; set; }
        public virtual PaymentStatus? PaymentStatus { get; set; }
    }
}
