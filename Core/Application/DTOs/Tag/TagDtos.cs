using System;

namespace Application.DTOs.Tag;

public record TagResponse(
    Guid Id,
    Guid UserId,
    string Name,
    string? ColorCode,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTagRequest(
    Guid UserId,
    string Name,
    string? ColorCode);

public record UpdateTagRequest(
    Guid UserId,
    string Name,
    string? ColorCode,
    bool IsBlocked);
