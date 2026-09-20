using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Nebim query için dinamik tool parametre tanımı.
/// </summary>
public class NebimQueryParameter : BaseEntity
{
    public Guid NebimQueryId { get; set; }
    public string ParameterName { get; set; } = string.Empty;
    public string JsonName { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsRequired { get; set; }
    public string? DefaultValue { get; set; }
    public int SortOrder { get; set; }

    public virtual NebimQuery NebimQuery { get; set; } = null!;
}
