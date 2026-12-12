using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontKnowledgeEntries — şirketin sohbete verdiği ön bilgi (kargo, iade, ödeme, beden tablosu…).
/// Aktif kayıtlar <see cref="SortOrder"/> sırasıyla AI talimatına girer.
/// </summary>
public class StorefrontKnowledgeEntry : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? CreatedUserId { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
