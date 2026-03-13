using System;

namespace Application.DTOs.SocialMedia;

// ══════════════════════════════════════
//  SOCIAL MEDIA ACCOUNT
// ══════════════════════════════════════

public record SocialMediaAccountResponse(
    Guid Id,
    Guid UserId,
    string Name,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSocialMediaAccountRequest(
    Guid UserId,
    string Name);

public record UpdateSocialMediaAccountRequest(
    Guid UserId,
    string Name,
    bool IsBlocked);

// ══════════════════════════════════════
//  SOCIAL MEDIA ACCOUNT DESCRIPTION
// ══════════════════════════════════════

public record SocialMediaAccountDescriptionResponse(
    Guid Id,
    Guid SocialMediaAccountId,
    string LangCode,
    string? Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSocialMediaAccountDescriptionRequest(
    Guid SocialMediaAccountId,
    string LangCode,
    string? Description);

public record UpdateSocialMediaAccountDescriptionRequest(
    Guid SocialMediaAccountId,
    string LangCode,
    string? Description,
    bool IsBlocked);

// ══════════════════════════════════════
//  SOCIAL MEDIA ACCOUNT PROPERTY
// ══════════════════════════════════════

public record SocialMediaAccountPropertyResponse(
    Guid Id,
    Guid SocialMediaAccountId,
    string Key,
    string Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSocialMediaAccountPropertyRequest(
    Guid SocialMediaAccountId,
    string Key,
    string Value);

public record UpdateSocialMediaAccountPropertyRequest(
    Guid SocialMediaAccountId,
    string Key,
    string Value,
    bool IsBlocked);
