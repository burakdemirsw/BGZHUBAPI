using System;

namespace Application.DTOs.App;

public record ApplicationPropertyResponse(
    Guid Id,
    Guid ApplicationId,
    Guid UserId,
    string Key,
    string Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateApplicationPropertyRequest(
    Guid ApplicationId,
    Guid UserId,
    string Key,
    string Value);

public record UpdateApplicationPropertyRequest(
    Guid ApplicationId,
    Guid UserId,
    string Key,
    string Value,
    bool IsBlocked);
