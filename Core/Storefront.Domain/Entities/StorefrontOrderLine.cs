using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontOrderLines — siparişin gönderildiği andaki ürün, adet ve fiyat.</summary>
public class StorefrontOrderLine : BaseEntity
{
    public Guid OrderId { get; set; }
    public string ExternalProductId { get; set; } = string.Empty;
    public string ExternalVariantId { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string? StockCode { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? VariantDescription { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; }
    public decimal LineTotal { get; set; }

    public virtual StorefrontOrder? Order { get; set; }
}
