using System;

namespace Application.DTOs.Menu;

public record UpdateMenuRequest(
    Guid? ParentId,
    string Name,
    string Description,
    string Url,
    string Icon,
    int OrderIndex,
    bool IsBlocked);
