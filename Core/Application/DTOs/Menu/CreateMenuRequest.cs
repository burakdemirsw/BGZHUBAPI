using System;

namespace Application.DTOs.Menu;

public record CreateMenuRequest(
    Guid? ParentId,
    string Name,
    string Description,
    string Url,
    string Icon,
    string? ColorCode,
    int OrderIndex,
    bool IsInvisible = false,
    bool IsTitle = false);
