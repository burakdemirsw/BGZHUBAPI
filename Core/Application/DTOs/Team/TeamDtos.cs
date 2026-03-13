using System;

namespace Application.DTOs.Team;

// ══════════════════════════════════════
//  TEAM
// ══════════════════════════════════════

public record TeamResponse(
    Guid Id,
    Guid CreatorId,
    string TeamName,
    string? ProfilePictureUrl,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTeamRequest(
    Guid CreatorId,
    string TeamName,
    string? ProfilePictureUrl);

public record UpdateTeamRequest(
    Guid CreatorId,
    string TeamName,
    string? ProfilePictureUrl,
    bool IsBlocked);

// ══════════════════════════════════════
//  TEAM INVITATION
// ══════════════════════════════════════

public record TeamInvitationResponse(
    Guid Id,
    Guid TeamId,
    Guid InvitingUserId,
    Guid InvitedUserId,
    string? InvitationCode,
    byte Status,
    DateTime? RespondedDate,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTeamInvitationRequest(
    Guid TeamId,
    Guid InvitingUserId,
    Guid InvitedUserId,
    string? InvitationCode);

public record UpdateTeamInvitationRequest(
    Guid TeamId,
    Guid InvitingUserId,
    Guid InvitedUserId,
    string? InvitationCode,
    byte Status,
    DateTime? RespondedDate,
    bool IsBlocked);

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
