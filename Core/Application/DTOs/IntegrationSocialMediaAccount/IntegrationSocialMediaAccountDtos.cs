using System;

namespace Application.DTOs.IntegrationSocialMediaAccount;

public record IntegrationSocialMediaAccountResponse(
    Guid Id,
    Guid IntegrationId,
    Guid SocialMediaAccountId,
    Guid UserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationSocialMediaAccountRequest(
    Guid IntegrationId,
    Guid SocialMediaAccountId,
    Guid UserId);

public record UpdateIntegrationSocialMediaAccountRequest(
    Guid IntegrationId,
    Guid SocialMediaAccountId,
    Guid UserId);
