using System;

namespace Application.DTOs.RoleUser;

public record UpdateRoleUserRequest(
    Guid RoleId,
    Guid UserId);
