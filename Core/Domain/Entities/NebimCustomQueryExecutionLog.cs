using System;
using Domain.Entities.Common;

namespace Domain.Entities;

/// <summary>
/// Nebim custom query çalıştırma log kaydı.
/// </summary>
public class NebimCustomQueryExecutionLog : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? AssistantId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string RouteType { get; set; } = string.Empty;
    public string RequestText { get; set; } = string.Empty;
    public string? TableName { get; set; }
    public string? PlanJson { get; set; }
    public string? SqlQuery { get; set; }
    public string? ResponseJson { get; set; }
    public int? DurationMs { get; set; }
    public int? RowCount { get; set; }
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
}
