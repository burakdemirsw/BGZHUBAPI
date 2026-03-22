using System;

namespace Application.DTOs.SubscriptionUsage;

public record SubscriptionUsageResponse(
    Guid Id,
    Guid CompanyId,
    string? CompanyName,
    Guid SubscriptionId,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    int UsedChatCount,
    int UsedMarketplaceReplyCount,
    int UsedChannelCount,
    int UsedUserCount,
    int UsedProductCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSubscriptionUsageRequest(
    Guid CompanyId,
    Guid SubscriptionId,
    DateTime PeriodStart,
    DateTime PeriodEnd);

public record UpdateSubscriptionUsageRequest(
    int UsedChatCount,
    int UsedMarketplaceReplyCount,
    int UsedChannelCount,
    int UsedUserCount,
    int UsedProductCount);
