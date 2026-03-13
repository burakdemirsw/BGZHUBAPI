using System;

namespace Application.DTOs.RoleUser;

public record CreateRoleUserRequest(
    Guid RoleId,
    Guid UserId);
