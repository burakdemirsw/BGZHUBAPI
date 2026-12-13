using System;
using System.Collections.Generic;
using Application.DTOs.Billing;

namespace Application.DTOs.Subscription;

/// <param name="AiCredit">Şirketin AI kredisi; yalnız listede ve geçerli abonelikte dolar.</param>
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
    int TotalMessageLimit,
    int UsedMessageCount,
    int RemainMessageCount,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string BillingPeriod,
    AiCreditStatus? AiCredit = null);
