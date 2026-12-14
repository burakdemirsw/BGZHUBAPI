using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontOrders — sohbette onaylanan sipariş ve dış sisteme gönderim sonucu.
/// <see cref="IdempotencyKey"/> aynı onayın ikinci kez sipariş açmasını engeller.
/// </summary>
public class StorefrontOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public Guid SessionId { get; set; }
    public Guid CartId { get; set; }
    public Guid CustomerId { get; set; }
    public string PaymentMethodCode { get; set; } = string.Empty;
    public Guid ShippingAddressId { get; set; }
    public Guid BillingAddressId { get; set; }
    public string CurrencyCode { get; set; } = "TRY";
    public decimal ProductTotal { get; set; }
    public decimal ShippingTotal { get; set; }
    /// <summary>Kapıda ödeme ücreti; GrandTotal'e dahildir.</summary>
    public decimal PaymentFee { get; set; }
    /// <summary>Sohbette verilen kuponun indirimi; GrandTotal'den düşülmüştür.</summary>
    public decimal DiscountTotal { get; set; }
    public string? CouponCode { get; set; }
    public decimal GrandTotal { get; set; }
    public byte StatusCode { get; set; } = 1;
    public string? ExternalOrderId { get; set; }
    public string? ExternalOrderNumber { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? SentDate { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? CustomerNote { get; set; }
    public string? CreatedIp { get; set; }

    public virtual ICollection<StorefrontOrderLine> Lines { get; set; } = [];
}
