using System;
using System.Collections.Generic;

namespace Application.DTOs.Nebim;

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
    string QueryText,
    string ResultMode,
    string RouteType,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    bool IsReadOnly,
    int TimeoutSeconds,
    int? MaxRows,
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
    string QueryText,
    string ResultMode,
    string RouteType,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    bool IsReadOnly,
    int TimeoutSeconds,
    int? MaxRows,
    string? ProcedureName,
    List<Guid>? CategoryIds);

public record UpdateNebimQueryRequest(
    Guid? CompanyId,
    string QueryKey,
    string ToolName,
    string ToolDescription,
    string QueryText,
    string ResultMode,
    string RouteType,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    bool IsReadOnly,
    int TimeoutSeconds,
    int? MaxRows,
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
    string ArgumentsJson,
    Guid? ConversationId = null);

public record NebimToolExecutionResponse(
    bool Success,
    string ToolName,
    string QueryKey,
    string RouteType,
    string ResponseJson,
    int? RowCount,
    int? DurationMs,
    string? Error);
