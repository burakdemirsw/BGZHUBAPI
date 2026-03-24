using System;

namespace Application.DTOs.RegisterInvitation;

public record SendRegisterInvitationRequest(
    string Name,
    string LastName,
    string Email,
    string Password,
    Guid CompanyId);

public record RegisterWithInvitationRequest(
    string Name,
    string LastName,
    string Email,
    string Password,
    Guid CompanyId,
    string Token);

public record RegisterInvitationResponse(
    Guid Id,
    Guid CompanyId,
    Guid InvitedByUserId,
    string Email,
    string Token,
    bool IsUsed,
    DateTime? UsedDate,
    DateTime ExpiredDate,
    bool IsActive,
    DateTime CreatedDate);
