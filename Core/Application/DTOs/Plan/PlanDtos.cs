using System;

namespace Application.DTOs.Plan;

public record PlanResponse(
    Guid Id,
    string Name,
    string? Description,
    decimal PriceMonthly,
    decimal? PriceYearly,
    int? MaxChatCount,
    int? MaxMessageCount,
    int MarketplaceReplyRatio,
    int? MaxConnectedChannels,
    int? MaxUserCount,
    int? MaxProductCount,
    bool HasAllIntegrations,
    bool HasAllCommunicationChannels,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePlanRequest(
    string Name,
    string? Description,
    decimal PriceMonthly,
    decimal? PriceYearly,
    int? MaxChatCount,
    int? MaxMessageCount,
    int MarketplaceReplyRatio,
    int? MaxConnectedChannels,
    int? MaxUserCount,
    int? MaxProductCount,
    bool HasAllIntegrations,
    bool HasAllCommunicationChannels,
    int SortOrder);

public record UpdatePlanRequest(
    string Name,
    string? Description,
    decimal PriceMonthly,
    decimal? PriceYearly,
    int? MaxChatCount,
    int? MaxMessageCount,
    int MarketplaceReplyRatio,
    int? MaxConnectedChannels,
    int? MaxUserCount,
    int? MaxProductCount,
    bool HasAllIntegrations,
    bool HasAllCommunicationChannels,
    int SortOrder,
    bool IsActive);
