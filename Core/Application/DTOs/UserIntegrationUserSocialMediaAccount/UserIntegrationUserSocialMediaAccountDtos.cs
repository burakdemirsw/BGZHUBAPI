using System;

namespace Application.DTOs.UserIntegrationUserSocialMediaAccount;

public record UserIntegrationUserSocialMediaAccountResponse(
    Guid Id,
    Guid CompanyId,
    Guid UserIntegrationUserId,
    Guid UserSocialMediaAccountId,
    Guid UserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateUserIntegrationUserSocialMediaAccountRequest(
    Guid CompanyId,
    Guid UserIntegrationUserId,
    Guid UserSocialMediaAccountId,
    Guid UserId);

public record UpdateUserIntegrationUserSocialMediaAccountRequest(
    Guid CompanyId,
    Guid UserIntegrationUserId,
    Guid UserSocialMediaAccountId,
    Guid UserId);
