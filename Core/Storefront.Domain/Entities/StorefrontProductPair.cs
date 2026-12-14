using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontProductPairs — sitenin son siparişlerinde birlikte alınan iki ürün; çift iki yönlü yazılır.</summary>
public class StorefrontProductPair : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public string ExternalProductId { get; set; } = string.Empty;
    public string RelatedExternalProductId { get; set; } = string.Empty;
    /// <summary>İkisinin birlikte alındığı sipariş sayısı.</summary>
    public int OrderCount { get; set; }
}
