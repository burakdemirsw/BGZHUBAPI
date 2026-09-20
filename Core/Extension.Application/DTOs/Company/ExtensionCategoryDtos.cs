using System;

namespace Extension.Application.DTOs.Company;

/// <summary>Extension kategorisi (pazaryeri, website, kargo, ERP, e-fatura ...).</summary>
public record ExtensionCategoryResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? PhotoUrl,
    int SortOrder,
    bool IsActive,
    int ExtensionCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateExtensionCategoryRequest(
    string Code,
    string Name,
    string? Description = null,
    string? PhotoUrl = null,
    int SortOrder = 0,
    bool IsActive = true);

public record UpdateExtensionCategoryRequest(
    string Name,
    string? Description = null,
    string? PhotoUrl = null,
    int SortOrder = 0,
    bool IsActive = true);
