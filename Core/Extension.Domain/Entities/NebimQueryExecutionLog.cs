using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Nebim query çalıştırma log kaydı.
/// </summary>
public class NebimQueryExecutionLog : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? ConversationId { get; set; }
    public Guid NebimQueryId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string QueryKey { get; set; } = string.Empty;
    public string RouteType { get; set; } = string.Empty;
    public string? RequestJson { get; set; }
    public string? ResponseJson { get; set; }
    public int? DurationMs { get; set; }
    public int? RowCount { get; set; }
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }

    public virtual NebimQuery NebimQuery { get; set; } = null!;
}
