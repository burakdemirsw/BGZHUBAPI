using System;

namespace Application.DTOs.Integration;

// ══════════════════════════════════════
//  INTEGRATION
// ══════════════════════════════════════

public record IntegrationResponse(
    Guid Id,
    string IntegrationDescription,
    string? PhotoUrl,
    Guid? IntegrationTypeId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationRequest(
    string IntegrationDescription,
    string? PhotoUrl,
    Guid? IntegrationTypeId);

public record UpdateIntegrationRequest(
    string IntegrationDescription,
    string? PhotoUrl,
    Guid? IntegrationTypeId);

// ══════════════════════════════════════
//  INTEGRATION USER
// ══════════════════════════════════════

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

public record UpdateIntegrationUserRequest(
    Guid IntegrationId,
    Guid UserId,
    bool IsBlocked);

// ══════════════════════════════════════
//  INTEGRATION PROPERTY
// ══════════════════════════════════════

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
