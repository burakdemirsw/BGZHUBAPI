using System;

namespace Application.DTOs.RoleMenu;

public record CreateRoleMenuRequest(
    Guid RoleId,
    Guid MenuId,
    bool CanView,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete);
