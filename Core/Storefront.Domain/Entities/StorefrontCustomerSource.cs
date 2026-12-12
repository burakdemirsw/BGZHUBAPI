using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontCustomerSources — müşterinin dış sistemdeki karşılığı (ör. Ticimax UyeID).
/// Bir müşteri her eklentide en fazla bir kez, bir dış kayıt da en fazla bir müşteriyle eşleşir.
/// </summary>
public class StorefrontCustomerSource : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public string SourceProvider { get; set; } = string.Empty;
    public Guid CompanyExtensionId { get; set; }
    public string ExternalCustomerId { get; set; } = string.Empty;
    public DateTime? LastSyncedDate { get; set; }

    public virtual StorefrontCustomer? Customer { get; set; }
}
