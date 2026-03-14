using System;

namespace Application.DTOs.SocialMedia;

// ══════════════════════════════════════
//  SOCIAL MEDIA ACCOUNT
// ══════════════════════════════════════

public record SocialMediaAccountResponse(
    Guid Id,
    string Name,
    string? PhotoUrl,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSocialMediaAccountRequest(
    string Name,
    string? PhotoUrl);

public record UpdateSocialMediaAccountRequest(
    string Name,
    string? PhotoUrl,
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
