using System;

namespace Application.DTOs.Integration;

public record IntegrationPropertyResponse(
    Guid Id,
    Guid IntegrationId,
    Guid UserId,
    string Key,
    string Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationPropertyRequest(
    Guid IntegrationId,
    Guid UserId,
    string Key,
    string Value);

public record UpdateIntegrationPropertyRequest(
    Guid IntegrationId,
    Guid UserId,
    string Key,
    string Value,
    bool IsBlocked);
