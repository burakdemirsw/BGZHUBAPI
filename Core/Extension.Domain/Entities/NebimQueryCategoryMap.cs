using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Nebim sorguları ile kategoriler arasındaki çoktan çoğa ilişki kaydı.
/// </summary>
public class NebimQueryCategoryMap : BaseEntity
{
    public Guid NebimQueryId { get; set; }
    public Guid NebimQueryCategoryId { get; set; }

    public virtual NebimQuery NebimQuery { get; set; } = null!;
    public virtual NebimQueryCategory NebimQueryCategory { get; set; } = null!;
}