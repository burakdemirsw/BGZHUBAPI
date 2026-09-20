using System;

namespace Ai.Application.DTOs.Tag;

public record TagResponse(
    Guid Id,
    Guid UserId,
    Guid CompanyId,
    string Name,
    string? ColorCode,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTagRequest(
    Guid UserId,
    Guid CompanyId,
    string Name,
    string? ColorCode);

public record UpdateTagRequest(
    string Name,
    string? ColorCode,
    bool IsBlocked);
