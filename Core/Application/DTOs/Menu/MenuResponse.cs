using System;

namespace Application.DTOs.Menu;

public record MenuResponse(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Description,
    string Url,
    string Icon,
    int OrderIndex,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
