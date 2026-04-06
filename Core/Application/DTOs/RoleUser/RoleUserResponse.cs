using System;

namespace Application.DTOs.RoleUser;

public record RoleUserResponse(
    Guid Id,
    Guid RoleId,
    Guid UserId,
    string RoleDescription,
    DateTime CreatedDate,
    DateTime UpdatedDate);
