using System;

namespace Application.DTOs.RoleMenu;

public record RoleMenuResponse(
    Guid Id,
    Guid RoleId,
    Guid MenuId,
    bool CanView,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
