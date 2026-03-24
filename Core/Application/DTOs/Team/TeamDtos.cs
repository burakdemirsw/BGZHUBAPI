using System;

namespace Application.DTOs.Team;

// ══════════════════════════════════════
//  TEAM
// ══════════════════════════════════════

public record TeamResponse(
    Guid Id,
    Guid CreatorId,
    Guid CompanyId,
    string TeamName,
    string? ProfilePictureUrl,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTeamRequest(
    Guid CreatorId,
    Guid CompanyId,
    string TeamName,
    string? ProfilePictureUrl);

public record UpdateTeamRequest(
    Guid CreatorId,
    Guid CompanyId,
    string TeamName,
    string? ProfilePictureUrl,
    bool IsBlocked);

// ══════════════════════════════════════
//  TEAM INVITATION
// ══════════════════════════════════════

public record TeamInvitationResponse(
    Guid Id,
    Guid TeamId,
    Guid CompanyId,
    Guid InvitingUserId,
    Guid InvitedUserId,
    string? InvitationCode,
    byte Status,
    DateTime? RespondedDate,
    DateTime? ExpiredDate,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTeamInvitationRequest(
    Guid TeamId,
    Guid CompanyId,
    Guid InvitingUserId,
    Guid InvitedUserId,
    string? InvitationCode,
    DateTime? ExpiredDate);

public record UpdateTeamInvitationRequest(
    Guid TeamId,
    Guid CompanyId,
    Guid InvitingUserId,
    Guid InvitedUserId,
    string? InvitationCode,
    byte Status,
    DateTime? RespondedDate,
    DateTime? ExpiredDate,
    bool IsBlocked);

// ── Invitation Utility DTOs ──

public record CheckUserExistByEmailRequest(string Email);

public record CheckUserExistByEmailResponse(bool Exists, Guid? UserId);

public record CheckInvitationUsableRequest(Guid InvitationId);

public record CheckInvitationUsableResponse(bool IsUsable, string Reason);

public record CreateInvitationMailRequest(
    Guid InvitationId,
    Guid MailSettingId);

// ══════════════════════════════════════
//  TEAM SETTING
// ══════════════════════════════════════

public record TeamSettingResponse(
    Guid Id,
    Guid TeamId,
    string Prop,
    string Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTeamSettingRequest(
    Guid TeamId,
    string Prop,
    string Value);

public record UpdateTeamSettingRequest(
    Guid TeamId,
    string Prop,
    string Value,
    bool IsBlocked);
