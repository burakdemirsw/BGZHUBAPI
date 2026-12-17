using System;

namespace Application.DTOs.Apps;

public record AppResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAppRequest(
    string Code,
    string Name,
    string? Description,
    bool IsActive = true);

/// <summary>
/// Kod güncellenmez: istemciler login'de uygulamayı koduyla gönderir.
/// </summary>
public record UpdateAppRequest(
    string Name,
    string? Description,
    bool IsActive);

public record AppUserResponse(
    Guid Id,
    Guid ApplicationId,
    string ApplicationCode,
    string ApplicationName,
    Guid UserId,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAppUserRequest(
    Guid ApplicationId,
    Guid UserId,
    bool IsActive = true);

public record UpdateAppUserRequest(bool IsActive);

/// <summary>Biten kurulum sihirbazı.</summary>
/// <param name="AppCode">AppCodes (örn. ORDER_SMS)</param>
public record AppSetupCompletedRequest(string? AppCode);
