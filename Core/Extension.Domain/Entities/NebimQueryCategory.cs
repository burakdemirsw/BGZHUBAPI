using System.Collections.Generic;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Nebim sorgularının sınıflandırılması için kullanılan kategori tanımı.
/// </summary>
public class NebimQueryCategory : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Keywords { get; set; }
    public bool IsActive { get; set; }

    public virtual ICollection<NebimQueryCategoryMap> QueryMappings { get; set; } = [];
}