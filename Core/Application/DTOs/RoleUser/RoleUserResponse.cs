using System;

namespace Application.DTOs.RoleUser;

public record RoleUserResponse(
    Guid Id,
    Guid RoleId,
    Guid UserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);
