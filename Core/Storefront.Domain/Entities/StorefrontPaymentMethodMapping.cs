using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontPaymentMethodMappings — eklenti başına ödeme yöntemi → dış sistemin ödeme alanları
/// (Ticimax: OdemeTipi, OdemeSecenekID, HavaleHesapID).
/// </summary>
public class StorefrontPaymentMethodMapping : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public string PaymentMethodCode { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public int ExternalPaymentType { get; set; }
    public int? ExternalPaymentOptionId { get; set; }
    public int? ExternalBankAccountId { get; set; }
    public Guid? CreatedUserId { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
