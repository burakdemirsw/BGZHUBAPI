using System;
using System.Collections.Generic;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Veritabanında tutulan Nebim tool/query tanımı.
/// </summary>
public class NebimQuery : BaseEntity
{
    public Guid? CompanyId { get; set; }
    public string QueryKey { get; set; } = string.Empty;
    public string ToolName { get; set; } = string.Empty;
    public string ToolDescription { get; set; } = string.Empty;
    public string? SchemaJson { get; set; }
    public string? ExamplePrompt { get; set; }
    public bool IsActive { get; set; }
    public string? ProcedureName { get; set; }

    public virtual Company? Company { get; set; }
    public virtual ICollection<NebimQueryCategoryMap> CategoryMappings { get; set; } = [];
    public virtual ICollection<NebimQueryParameter> Parameters { get; set; } = [];
}
