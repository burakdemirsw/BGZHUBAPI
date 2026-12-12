#nullable enable

using System;
using System.Collections.Generic;

namespace Application.DTOs.Billing;

/// <summary>dbo.Subscriptions.BillingPeriod</summary>
public static class SubscriptionBillingPeriods
{
    public const string Monthly = "MONTHLY";
    public const string Yearly = "YEARLY";
    public const string Trial = "TRIAL";

    public static bool IsPayable(string? period) => period is Monthly or Yearly;
}

/// <summary>dbo.SubscriptionPayments.Status</summary>
public static class SubscriptionPaymentStatuses
{
    public const string Pending = "PENDING";
    public const string Paid = "PAID";
    public const string Failed = "FAILED";
}

/// <summary>Şirketin abonelik durumu (hesaplanır, saklanmaz).</summary>
public static class SubscriptionStates
{
    public const string None = "NONE";
    public const string Trial = "TRIAL";
    public const string Active = "ACTIVE";
    public const string Expiring = "EXPIRING";
    public const string Expired = "EXPIRED";
}

/// <summary>AI cevap hakkı. MonthlyLimit 0 ise sınırsızdır; ek hak yalnız aylık hak aşılınca harcanır.</summary>
public record AiAnswerQuota(
    int MonthlyLimit,
    int UsedThisPeriod,
    int ExtraRemaining,
    DateTime PeriodStart,
    DateTime PeriodEnd)
{
    public bool IsUnlimited => MonthlyLimit <= 0;
    public int Remaining => IsUnlimited ? 0 : Math.Max(0, MonthlyLimit - UsedThisPeriod) + ExtraRemaining;
    public bool IsExhausted => !IsUnlimited && Remaining <= 0;
}

/// <summary>Bir gün verilen AI cevabı sayısı.</summary>
public record AiAnswerDayCount(DateTime Day, int Count);

/// <summary>Aboneliğim ekranı: paket, süre, kullanım ve ödeme için gereken bilgiler. Limitlerde 0 = sınırsız.</summary>
public record SubscriptionOverviewResponse(
    string State,
    string? CompanyName,
    Guid? PlanId,
    string? PlanName,
    string? BillingPeriod,
    DateTime? StartDate,
    DateTime? EndDate,
    int DaysRemaining,
    List<string> AppCodes,
    AiAnswerQuota? AiAnswers,
    int MaxUserCount,
    int UserCount,
    int MaxWebsiteCount,
    int WebsiteCount,
    bool CanPurchase,
    bool IsCardPaymentEnabled,
    decimal VatRate,
    string? BillingPhone,
    string? BillingAddress);

/// <summary>Uygulamalar ekranındaki kısa uyarı için durum.</summary>
public record SubscriptionStateResponse(string State, string? PlanName, DateTime? EndDate, int DaysRemaining, bool IsAiAnswerExhausted);

/// <summary>Sistem Yöneticisi'nin şirkete paket ataması; tutar verilirse ödeme kaydı da yazılır (havale vb.).</summary>
public record AssignSubscriptionRequest(
    Guid CompanyId,
    Guid PlanId,
    string BillingPeriod,
    DateTime? EndDate,
    decimal? PaidAmount,
    string? PaymentMethod);

public record AiQuotaPackResponse(Guid Id, string Name, int AnswerCount, decimal Price, string CurrencyCode, int SortOrder, bool IsActive);

public record SaveAiQuotaPackRequest(Guid? Id, string Name, int AnswerCount, decimal Price, string CurrencyCode, int SortOrder, bool IsActive);

/// <summary>Ne alınacağı: ya paket (PlanId + BillingPeriod) ya ek AI paketi (AiQuotaPackId).</summary>
public record CheckoutItemRequest(Guid? PlanId, string? BillingPeriod, Guid? AiQuotaPackId);

/// <summary>Ödenecek tutarın dökümü; NetAmount, VatAmount ve TotalAmount TL'dir.</summary>
public record CheckoutQuoteResponse(
    string Description,
    decimal ListPrice,
    string ListCurrency,
    decimal ExchangeRate,
    decimal NetAmount,
    decimal VatRate,
    decimal VatAmount,
    decimal TotalAmount);

public record StartCheckoutRequest(Guid? PlanId, string? BillingPeriod, Guid? AiQuotaPackId, string Phone, string Address);

public record StartCheckoutResponse(Guid PaymentId, string IframeUrl, CheckoutQuoteResponse Quote);

public record CheckoutStatusResponse(string Status, string? Description, string? ErrorMessage);

/// <summary>PayTR Bildirim URL'sine gelen alanlar.</summary>
public record PayTrCallback(
    string MerchantOid,
    string Status,
    string TotalAmount,
    string Hash,
    string? TestMode,
    string? FailedReasonMessage);

/// <summary>PayTR ödeme formu isteği; tutar KDV dahil TL'dir.</summary>
public record PayTrFormRequest(
    string MerchantOid,
    string UserIp,
    string Email,
    string UserName,
    string Phone,
    string Address,
    string ItemName,
    decimal Amount,
    string ReturnUrl);
