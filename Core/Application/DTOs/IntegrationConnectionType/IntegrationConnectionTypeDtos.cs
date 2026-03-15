using System;

namespace Application.DTOs.IntegrationConnectionType;

public record IntegrationConnectionTypeResponse(
    Guid Id,
    string ConnectionTypeCode,
    string Name,
    string? Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationConnectionTypeRequest(
    string ConnectionTypeCode,
    string Name,
    string? Description);

public record UpdateIntegrationConnectionTypeRequest(
    string ConnectionTypeCode,
    string Name,
    string? Description,
    bool IsBlocked);
