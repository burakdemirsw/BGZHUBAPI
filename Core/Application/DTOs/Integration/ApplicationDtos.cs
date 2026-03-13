using System;

namespace Application.DTOs.Integration;

public record IntegrationResponse(
    Guid Id,
    string IntegrationDescription,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationRequest(
    string IntegrationDescription);

public record UpdateIntegrationRequest(
    string IntegrationDescription);
