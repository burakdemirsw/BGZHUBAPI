using System;

namespace Application.DTOs.App;

public record ApplicationUserResponse(
    Guid Id,
    Guid ApplicationId,
    Guid UserId,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateApplicationUserRequest(
    Guid ApplicationId,
    Guid UserId);

public record UpdateApplicationUserRequest(
    Guid ApplicationId,
    Guid UserId,
    bool IsBlocked);
