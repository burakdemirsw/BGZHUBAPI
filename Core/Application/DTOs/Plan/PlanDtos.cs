using System;

namespace Application.DTOs.Plan;

public record PlanResponse(
    Guid Id,
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxMessageCount,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePlanRequest(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxMessageCount,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder);

public record UpdatePlanRequest(
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxMessageCount,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    int SortOrder,
    bool IsActive);
