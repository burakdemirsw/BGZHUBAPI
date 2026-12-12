using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Company;

public record ExtensionFunctionToolResponse(
    Guid Id,
    Guid ExtensionId,
    string ExtensionCode,
    string ExtensionName,
    Guid? CompanyId,
    string ToolName,
    string ToolDescription,
    string? ParametersJson,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    int TimeoutSeconds,
    int SortOrder,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string ToolType = "READ",
    bool IsAllowedByDefault = true,
    string? DisplayName = null);

public record CreateExtensionFunctionToolRequest(
    Guid ExtensionId,
    Guid? CompanyId,
    string ToolName,
    string ToolDescription,
    string? ParametersJson,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive = true,
    int TimeoutSeconds = 30,
    int SortOrder = 0);

public record UpdateExtensionFunctionToolRequest(
    Guid ExtensionId,
    Guid? CompanyId,
    string ToolName,
    string ToolDescription,
    string? ParametersJson,
    string? SchemaJson,
    string? ExamplePrompt,
    bool IsActive,
    int TimeoutSeconds,
    int SortOrder);

/// <summary>
/// Koddaki hardcoded tool tanımlarının DB ile senkronizasyon sonucu.
/// </summary>
public record ExtensionFunctionToolSyncResponse(
    int InsertedCount,
    int UpdatedCount,
    int UnchangedCount,
    List<string> ExtensionsWithoutTools,
    List<ExtensionFunctionToolResponse> Items);
