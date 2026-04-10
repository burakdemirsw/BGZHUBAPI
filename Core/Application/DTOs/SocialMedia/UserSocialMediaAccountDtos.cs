using System;

namespace Application.DTOs.SocialMedia;

public record UserSocialMediaAccountResponse(
    Guid Id,
    Guid CompanyId,
    Guid UserId,
    Guid SocialMediaAccountId,
    string? SocialMediaAccountName,
    string? SocialMediaAccountPhotoUrl,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateUserSocialMediaAccountRequest(
    Guid CompanyId,
    Guid UserId,
    Guid SocialMediaAccountId);

public record UpdateUserSocialMediaAccountRequest(
    Guid CompanyId,
    Guid UserId,
    Guid SocialMediaAccountId,
    bool IsBlocked);

public record DeleteUserSocialMediaAccountWithRelationsRequest(
    Guid Id,
    Guid CompanyId);
