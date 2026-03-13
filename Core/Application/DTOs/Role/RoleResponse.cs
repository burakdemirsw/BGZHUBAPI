using System;

namespace Application.DTOs.Role;

public record RoleResponse(
    Guid Id,
    string RoleDescription,
    DateTime CreatedDate,
    DateTime UpdatedDate);
