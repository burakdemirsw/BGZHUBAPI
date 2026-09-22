using System;

namespace Extension.Application.DTOs.Company;

public record ExtensionSettingCategoryResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive,
    int SettingDefinitionCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateExtensionSettingCategoryRequest(
    string Code,
    string Name,
    string? Description = null,
    int SortOrder = 0,
    bool IsActive = true);

/// <summary>Kategori kodu değiştirilmez: ayar tanımları koda FK verir.</summary>
public record UpdateExtensionSettingCategoryRequest(
    string Name,
    string? Description = null,
    int SortOrder = 0,
    bool IsActive = true);
