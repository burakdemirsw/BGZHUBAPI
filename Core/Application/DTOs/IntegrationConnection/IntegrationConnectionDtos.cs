using System;

namespace Application.DTOs.IntegrationConnection;

public record IntegrationConnectionResponse(
    Guid Id,
    Guid? UserId,
    string? UserName,
    string? UserLastName,
    Guid CompanyId,
    string? CompanyName,
    Guid IntegrationUserId,
    string? IntegrationDescription,
    Guid ConnectionTypeId,
    string? ConnectionTypeName,
    string? ConnectionTypeCode,
    string Name,
    string Url,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationConnectionRequest(
    Guid UserId,
    Guid CompanyId,
    Guid IntegrationUserId,
    Guid ConnectionTypeId,
    string Name,
    string Url);

public record UpdateIntegrationConnectionRequest(
    Guid? UserId,
    Guid CompanyId,
    Guid IntegrationUserId,
    Guid ConnectionTypeId,
    string Name,
    string Url,
    bool IsBlocked);
