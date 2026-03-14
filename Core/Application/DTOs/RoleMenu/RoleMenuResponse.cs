using System;

namespace Application.DTOs.RoleMenu;

public record RoleMenuResponse(
    Guid Id,
    Guid RoleId,
    Guid MenuId,

    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
