using System;

namespace Application.DTOs.TeamUser;

public record TeamUserResponse(
    Guid Id,
    Guid TeamId,
    Guid UserId,
    Guid CompanyId,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTeamUserRequest(
    Guid TeamId,
    Guid UserId,
    Guid CompanyId);

public record UpdateTeamUserRequest(
    Guid TeamId,
    Guid UserId,
    Guid CompanyId,
    bool IsActive);
