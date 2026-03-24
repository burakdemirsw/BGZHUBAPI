using System;

namespace Application.DTOs.User;

public record UserResponse(
    Guid Id,
    string Name,
    string LastName,
    string Email,
    string Gender,
    DateTime LastLoginDate,
    bool IsBlocked,
    bool? IsMailConfirmed,
    DateTime CreatedDate,
    DateTime UpdatedDate);
