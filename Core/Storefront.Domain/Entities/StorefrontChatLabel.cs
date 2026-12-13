using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontChatLabels — şirketin sohbet etiketi (ör. "VIP", "İade bekliyor"); adı şirkette benzersizdir.
/// </summary>
public class StorefrontChatLabel : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Sohbetler ekranında ayrı görünüm (liste) olarak da gösterilir.</summary>
    public bool IsList { get; set; } = true;
}
