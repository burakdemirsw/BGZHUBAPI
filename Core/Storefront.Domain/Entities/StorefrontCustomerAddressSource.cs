using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontCustomerAddressSources — adresin dış sistemdeki karşılığı (ör. Ticimax adres ID).</summary>
public class StorefrontCustomerAddressSource : BaseEntity
{
    public Guid AddressId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public string ExternalAddressId { get; set; } = string.Empty;
    public DateTime? LastSyncedDate { get; set; }

    public virtual StorefrontCustomerAddress? Address { get; set; }
}
