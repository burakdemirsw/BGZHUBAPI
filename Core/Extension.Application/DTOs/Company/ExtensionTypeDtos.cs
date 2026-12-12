using System;

namespace Extension.Application.DTOs.Company;

/// <summary>Eklentinin bağlantı tipi (API, Webhook, MCP ...).</summary>
public record ExtensionTypeResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive,
    int ExtensionCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateExtensionTypeRequest(
    string Code,
    string Name,
    string? Description = null,
    int SortOrder = 0,
    bool IsActive = true);

/// <summary>Kod değişmez: eklentiler tipe kod ile bağlıdır.</summary>
public record UpdateExtensionTypeRequest(
    string Name,
    string? Description = null,
    int SortOrder = 0,
    bool IsActive = true);
