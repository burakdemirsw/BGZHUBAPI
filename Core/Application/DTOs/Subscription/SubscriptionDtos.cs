using System;

namespace Application.DTOs.Subscription;

public record SubscriptionResponse(
    Guid Id,
    Guid CompanyId,
    string? CompanyName,
    Guid PlanId,
    string? PlanName,
    DateTime StartDate,
    DateTime EndDate,
    bool IsActive,
    bool IsCancelled,
    DateTime? CancelledDate,
    Guid? CancelledUserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateSubscriptionRequest(
    Guid CompanyId,
    Guid PlanId,
    DateTime StartDate,
    DateTime EndDate);

public record UpdateSubscriptionRequest(
    Guid CompanyId,
    Guid PlanId,
    DateTime StartDate,
    DateTime EndDate,
    bool IsActive,
    bool IsCancelled,
    DateTime? CancelledDate,
    Guid? CancelledUserId);
