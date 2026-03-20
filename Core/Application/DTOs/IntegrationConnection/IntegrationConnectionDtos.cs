using System;

namespace Application.DTOs.IntegrationConnection;

public record IntegrationConnectionResponse(
    Guid Id,
    Guid IntegrationId,
    Guid ConnectionTypeId,
    Guid CompanyId,
    string Name,
    string Url,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationConnectionRequest(
    Guid IntegrationId,
    Guid ConnectionTypeId,
    Guid CompanyId,
    string Name,
    string Url);

public record UpdateIntegrationConnectionRequest(
    Guid IntegrationId,
    Guid ConnectionTypeId,
    Guid CompanyId,
    string Name,
    string Url,
    bool IsBlocked);
