using System;

namespace Application.DTOs.UserType;

public record UserTypeResponse(
    Guid Id,
    string Name,
    string Code,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateUserTypeRequest(
    string Name,
    string Code);

public record UpdateUserTypeRequest(
    string Name,
    string Code);
