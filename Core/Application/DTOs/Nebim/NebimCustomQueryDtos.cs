using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Application.DTOs.Nebim;

/// <summary>
/// AI tarafından üretilen, SQL içermeyen sorgu planı filtresi.
/// </summary>
public sealed class NebimQueryPlanFilter
{
    [JsonPropertyName("column")]
    public string Column { get; set; } = string.Empty;

    /// <summary>eq, ne, gt, gte, lt, lte, contains, startswith, between</summary>
    [JsonPropertyName("operator")]
    public string Operator { get; set; } = "eq";

    [JsonPropertyName("value")]
    public string? Value { get; set; }

    /// <summary>between operatörü için ikinci değer.</summary>
    [JsonPropertyName("value2")]
    public string? Value2 { get; set; }
}

/// <summary>
/// Sorgu planı metriği (aggregate).
/// </summary>
public sealed class NebimQueryPlanMetric
{
    /// <summary>sum, count, count_distinct, min, max, avg</summary>
    [JsonPropertyName("aggregate")]
    public string Aggregate { get; set; } = "sum";

    /// <summary>
    /// Geriye dönük uyumluluk için 'function' alanını da kabul eder.
    /// Model bazı yanıtlarda aggregate yerine function döndürebilir.
    /// </summary>
    [JsonPropertyName("function")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Function
    {
        get => null;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
                Aggregate = value;
        }
    }

    [JsonPropertyName("column")]
    public string Column { get; set; } = string.Empty;

    [JsonPropertyName("alias")]
    public string? Alias { get; set; }
}

/// <summary>
/// Sorgu planı sıralaması.
/// </summary>
public sealed class NebimQueryPlanSort
{
    [JsonPropertyName("column")]
    public string Column { get; set; } = string.Empty;

    /// <summary>asc veya desc</summary>
    [JsonPropertyName("direction")]
    public string Direction { get; set; } = "desc";
}

/// <summary>
/// AI'ın ürettiği sorgu planı. SQL üretimi uygulama tarafındaki builder ile yapılır.
/// </summary>
public sealed class NebimQueryPlan
{
    [JsonPropertyName("table")]
    public string Table { get; set; } = string.Empty;

    [JsonPropertyName("columns")]
    public List<string>? Columns { get; set; }

    [JsonPropertyName("groupBy")]
    public List<string>? GroupBy { get; set; }

    [JsonPropertyName("metrics")]
    public List<NebimQueryPlanMetric>? Metrics { get; set; }

    [JsonPropertyName("filters")]
    public List<NebimQueryPlanFilter>? Filters { get; set; }

    [JsonPropertyName("sort")]
    public List<NebimQueryPlanSort>? Sort { get; set; }

    [JsonPropertyName("limit")]
    public int? Limit { get; set; }
}

/// <summary>
/// Custom query çalıştırma sonucu.
/// </summary>
public sealed record NebimCustomQueryResult(
    bool Success,
    string? Table,
    string? PlanJson,
    string? Sql,
    string ResponseJson,
    int? RowCount,
    int? DurationMs,
    string? Error)
{
    public static NebimCustomQueryResult Failed(string error, string? table = null, string? planJson = null)
        => new(false, table, planJson, null, "[]", null, null, error);
}

/// <summary>
/// Local planner (OpenAI'sız) SQL taslağı üretim isteği.
/// </summary>
public sealed record NebimLocalSqlGenerationRequest(
    Guid CompanyId,
    string Message,
    Guid? ConversationId = null);
