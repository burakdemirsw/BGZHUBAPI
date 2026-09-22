using System;

namespace Application.DTOs.Menu;

public record MenuResponse(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Description,
    string Url,
    string Icon,
    string? ColorCode,
    int OrderIndex,
    bool IsBlocked,
    bool IsInvisible,
    bool IsTitle,
    DateTime CreatedDate,
    DateTime UpdatedDate);
