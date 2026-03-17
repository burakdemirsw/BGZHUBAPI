using System;

namespace Application.DTOs.ContactType;

public record ContactTypeResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateContactTypeRequest(
    string Name,
    string? Description);

public record UpdateContactTypeRequest(
    string Name,
    string? Description,
    bool IsBlocked);
