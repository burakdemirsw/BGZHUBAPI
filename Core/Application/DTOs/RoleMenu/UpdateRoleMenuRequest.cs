namespace Application.DTOs.RoleMenu;

public record UpdateRoleMenuRequest(
    bool CanView,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete,
    bool IsBlocked);
