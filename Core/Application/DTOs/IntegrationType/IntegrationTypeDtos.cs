using System;

namespace Application.DTOs.IntegrationType;

public record IntegrationTypeResponse(
    Guid Id,
    string IntegrationTypeCode,
    string Name,
    string? Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationTypeRequest(
    string IntegrationTypeCode,
    string Name,
    string? Description);

public record UpdateIntegrationTypeRequest(
    string IntegrationTypeCode,
    string Name,
    string? Description,
    bool IsBlocked);
