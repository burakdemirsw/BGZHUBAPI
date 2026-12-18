using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Nebim;

public record NebimQueryParameterResponse(
    Guid Id,
    Guid NebimQueryId,
    string ParameterName,
    string JsonName,
    string DataType,
    string Description,
    bool IsRequired,
    string? DefaultValue,
    int SortOrder,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record NebimQueryCategoryResponse(
    Guid Id,
    string Name,
    string? Description,
    string? Keywords,
    bool IsActive);

public record CreateNebimQueryCategoryRequest(
    string Name,
    string? Description,
    string? Keywords,
    bool IsActive);

public record UpdateNebimQueryCategoryRequest(
    string Name,
    string? Description,
    string? Keywords,
    bool IsActive);

public record NebimQueryResponse(
    Guid Id,
    Guid? CompanyId,
    string QueryKey,
    string ToolName,
    string ToolDescription,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    string? ProcedureName,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    List<NebimQueryCategoryResponse> Categories,
    List<NebimQueryParameterResponse> Parameters);

public record CreateNebimQueryRequest(
    Guid? CompanyId,
    string QueryKey,
    string ToolName,
    string ToolDescription,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    string? ProcedureName,
    List<Guid>? CategoryIds);

public record UpdateNebimQueryRequest(
    Guid? CompanyId,
    string QueryKey,
    string ToolName,
    string ToolDescription,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    string? ProcedureName,
    List<Guid>? CategoryIds);

public record CreateNebimQueryParameterRequest(
    Guid NebimQueryId,
    string ParameterName,
    string JsonName,
    string DataType,
    string Description,
    bool IsRequired,
    string? DefaultValue,
    int SortOrder);

public record UpdateNebimQueryParameterRequest(
    Guid NebimQueryId,
    string ParameterName,
    string JsonName,
    string DataType,
    string Description,
    bool IsRequired,
    string? DefaultValue,
    int SortOrder);

public record NebimQueryExecutionRequest(
    Guid CompanyId,
    string ToolName,
    string ArgumentsJson);

public record NebimToolExecutionResponse(
    bool Success,
    string ToolName,
    string QueryKey,
    string RouteType,
    string ResponseJson,
    int? RowCount,
    int? DurationMs,
    string? Error)
{
    /// <summary>Sağlayıcının bildirdiği toplam kayıt sayısı (<see cref="RowCount"/> dönen sayfanın adedidir); bilinmiyorsa null.</summary>
    public int? TotalCount { get; init; }

    /// <summary>Kayıtlar sohbet ekranında gösterilsin mi; kullanıcı yalnız sayı / özet sorduysa false.</summary>
    public bool IsShownOnScreen { get; init; } = true;

    /// <summary>Sonucun sohbette görünen adı (müşterinin diliyle); boşsa sonuç başlıksız gösterilir, araç adı gösterilmez.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Aracın çalıştırıldığı argümanlar (JSON).</summary>
    public string? ArgumentsJson { get; init; }

    /// <summary>Sonuç, bütün kayıtlarıyla Excel'e aktarılabilen bir listedir.</summary>
    public bool IsExportable { get; init; }

    /// <summary>Aracın modele verilmek üzere kendi hazırladığı sonuç (özel rapor); boşsa <see cref="ResponseJson"/> özetlenir.</summary>
    public string? ModelResultJson { get; init; }

    /// <summary>
    /// Modele <see cref="ResponseJson"/> yerine önizlenecek kısa kayıtlar; önizleme iç listeleri kesmez. Boşsa ResponseJson önizlenir.
    /// </summary>
    public string? ModelDataJson { get; init; }
}
