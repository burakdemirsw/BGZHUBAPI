using System;

namespace Application.DTOs.SocialMedia;

public record UserSocialMediaAccountResponse(
    Guid Id,
    Guid UserId,
    Guid SocialMediaAccountId,
    string? SocialMediaAccountName,
    string? SocialMediaAccountPhotoUrl,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateUserSocialMediaAccountRequest(
    Guid UserId,
    Guid SocialMediaAccountId);

public record UpdateUserSocialMediaAccountRequest(
    Guid UserId,
    Guid SocialMediaAccountId,
    bool IsBlocked);
