using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Veritabanında tutulan extension function tool tanımı.
/// NebimQuery'nin extension karşılığıdır: bir extension'a bağlı, LLM'e sunulacak tool adı, açıklaması ve parametre şeması burada saklanır.
/// CompanyId null ise tanım tüm şirketler için geçerlidir.
/// </summary>
public class ExtensionFunctionTool : BaseEntity
{
    public Guid ExtensionId { get; set; }
    public Guid? CompanyId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string ToolDescription { get; set; } = string.Empty;
    public string? ParametersJson { get; set; }
    public string? SchemaJson { get; set; }
    public string? ExamplePrompt { get; set; }
    public bool IsActive { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 30;
    public int SortOrder { get; set; }

    public virtual ExtensionDefinition Extension { get; set; } = null!;
    public virtual Company? Company { get; set; }
}
