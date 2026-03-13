using System;

namespace Application.DTOs.Integration;

public record IntegrationUserResponse(
    Guid Id,
    Guid IntegrationId,
    Guid UserId,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationUserRequest(
    Guid IntegrationId,
    Guid UserId);

public record UpdateIntegrationRequest(
    Guid IntegrationId,
    Guid UserId,
    bool IsBlocked);
