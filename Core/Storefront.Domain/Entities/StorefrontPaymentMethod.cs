using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontPaymentMethods — sohbette sunulan ödeme yöntemleri (şirketten bağımsız kod tablosu).</summary>
public class StorefrontPaymentMethod : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsCashOnDelivery { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
