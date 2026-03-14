using System;

namespace Application.DTOs.SocialMedia;

// ══════════════════════════════════════
//  SOCIAL MEDIA ACCOUNT
// ══════════════════════════════════════

public record SocialMediaAccountResponse(
    Guid Id,
    string Name,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSocialMediaAccountRequest(
    string Name);

public record UpdateSocialMediaAccountRequest(
    string Name,
    bool IsBlocked);

// ══════════════════════════════════════
//  USER SOCIAL MEDIA ACCOUNT PROPERTY
// ══════════════════════════════════════

public record SocialMediaAccountPropertyResponse(
    Guid Id,
    Guid UserSocialMediaAccountId,
    string Key,
    string Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSocialMediaAccountPropertyRequest(
    Guid UserSocialMediaAccountId,
    string Key,
    string Value);

public record UpdateSocialMediaAccountPropertyRequest(
    Guid UserSocialMediaAccountId,
    string Key,
    string Value,
    bool IsBlocked);
