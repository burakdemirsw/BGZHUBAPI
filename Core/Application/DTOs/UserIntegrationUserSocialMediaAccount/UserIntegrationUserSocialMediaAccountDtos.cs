using System;

namespace Application.DTOs.UserIntegrationUserSocialMediaAccount;

public record UserIntegrationUserSocialMediaAccountResponse(
    Guid Id,
    Guid CompanyId,
    Guid IntegrationUserId,
    string? IntegrationDescription,
    Guid UserSocialMediaAccountId,
    string? SocialMediaAccountName,
    Guid UserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateUserIntegrationUserSocialMediaAccountRequest(
    Guid CompanyId,
    Guid IntegrationUserId,
    Guid UserSocialMediaAccountId,
    Guid UserId);

public record UpdateUserIntegrationUserSocialMediaAccountRequest(
    Guid CompanyId,
    Guid IntegrationUserId,
    Guid UserSocialMediaAccountId,
    Guid UserId);
