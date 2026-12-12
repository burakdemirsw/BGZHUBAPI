using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontCatalogSyncStates — eklenti başına ürün dizini senkronunun son durumu.</summary>
public class StorefrontCatalogSyncState : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public int ProductCount { get; set; }
    /// <summary>Son başarılı senkron.</summary>
    public DateTime? LastSyncedDate { get; set; }
    public DateTime? LastRunDate { get; set; }
    public byte? LastRunStatus { get; set; }
    public string? LastErrorMessage { get; set; }
}
