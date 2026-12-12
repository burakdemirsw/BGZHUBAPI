using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCartLines — sepetteki ürün (varyant). <see cref="UnitPrice"/> son okunan fiyattır;
/// sipariş verilirken fiyat dış sistemden yeniden okunur.
/// </summary>
public class StorefrontCartLine : BaseEntity
{
    public Guid CartId { get; set; }
    public string ExternalProductId { get; set; } = string.Empty;
    public string ExternalVariantId { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string? StockCode { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? VariantDescription { get; set; }
    public string? ImageUrl { get; set; }
    public string? ProductUrl { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    public virtual StorefrontCart? Cart { get; set; }
}
