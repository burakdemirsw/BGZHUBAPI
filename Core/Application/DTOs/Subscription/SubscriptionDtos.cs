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

public record CreateSubscriptionRequest(
    Guid CompanyId,
    Guid PlanId,
    DateTime StartDate,
    DateTime EndDate,
    int TotalMessageLimit);

public record UpdateSubscriptionRequest(
    Guid CompanyId,
    Guid PlanId,
    DateTime StartDate,
    DateTime EndDate,
    bool IsActive,
    bool IsCancelled,
    DateTime? CancelledDate,
    Guid? CancelledUserId,
    int TotalMessageLimit,
    int UsedMessageCount,
    int RemainMessageCount);

/// <summary>
/// Abonelik değiştirme isteği.
/// Mevcut aktif abonelik CompanyId ile otomatik bulunur.
/// Kalan mesaj hakkı yeni aboneliğe aktarılır.
/// Tarihler otomatik: bugün → +1 ay. Limit yeni planın MaxMessageCount değerinden alınır.
/// </summary>
public record ChangeSubscriptionRequest(
    Guid CompanyId,
    Guid NewPlanId);

// ── Plan Detay ──────────────────────────────────────────────────────────────

/// <summary>
/// Plan'ın tüm bilgilerini içerir.
/// </summary>
public record PlanDetailInfo(
    Guid PlanId,
    string Name,
    string Description,
    decimal PriceMonthly,
    decimal PriceYearly,
    string CurrencyCode,
    int MaxMessageCount,
    int MaxConnectedWebsites,
    int MaxUserCount,
    int MaxConnectedSocialMediaAccountCount,
    bool IsActive);

// ── Ödeme Geçmişi ───────────────────────────────────────────────────────────

/// <summary>
/// Aboneliğe ait tek bir ödeme kaydı.
/// </summary>
public record SubscriptionPaymentInfo(
    Guid Id,
    decimal Amount,
    string Currency,
    string? PaymentMethod,
    DateTime PaymentDate,
    bool IsSuccess,
    string? ErrorMessage);

// ── Kullanım Geçmişi ────────────────────────────────────────────────────────

/// <summary>
/// Dönemsel mesaj kullanım kaydı.
/// </summary>
public record SubscriptionUsageInfo(
    Guid Id,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    int UsedMessage);

// ── Ana Detay Response ──────────────────────────────────────────────────────

/// <summary>
/// Firma'nın aktif abonelik + plan + kullanım detaylarını döner.
/// Aktif abonelik yoksa yalnızca HasActiveSubscription = false döner.
/// </summary>
public record CompanySubscriptionDetailResponse(
    Guid CompanyId,
    string? CompanyName,
    bool HasActiveSubscription,

    // Abonelik bilgisi (null ise aktif abonelik yok)
    Guid? SubscriptionId,
    DateTime? SubscriptionStartDate,
    DateTime? SubscriptionEndDate,
    bool? IsCancelled,
    DateTime? CancelledDate,

    // Mesaj sayaçları
    int TotalMessageLimit,
    int UsedMessageCount,
    int RemainMessageCount,
    double UsagePercentage,
    int DaysRemaining,

    // Plan detayı
    PlanDetailInfo? Plan,

    // Ödeme geçmişi
    List<SubscriptionPaymentInfo> Payments,

    // Dönemsel kullanım geçmişi
    List<SubscriptionUsageInfo> Usages);
