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

/// <summary>Aboneliğim ekranı: paket, süre, kullanım ve ödeme için gereken bilgiler. Limitlerde 0 = sınırsız.</summary>
/// <param name="AiCredit">AI kredisi; şirkete hiç paket atanmamış ve kredi yüklenmemişse boş.</param>
/// <param name="CreditLoad">Kredi yükleme alanı; geçerli paketi yoksa ya da döviz kuru okunamadıysa boş.</param>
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
    AiCreditStatus? AiCredit,
    AiCreditLoadOptions? CreditLoad,
    int MaxUserCount,
    int UserCount,
    int MaxWebsiteCount,
    int WebsiteCount,
    bool CanPurchase,
    bool IsCardPaymentEnabled,
    decimal VatRate,
    string? BillingPhone,
    string? BillingAddress);

/// <summary>Yan menüdeki paket / kalan kredi ve Uygulamalar ekranındaki kısa uyarı için durum.</summary>
public record SubscriptionStateResponse(
    string State, string? PlanName, DateTime? EndDate, int DaysRemaining, bool IsAiCreditLow, bool IsAiCreditExhausted,
    AiCreditStatus? AiCredit);

/// <summary>Sistem Yöneticisi'nin şirkete paket ataması; tutar verilirse ödeme kaydı da yazılır (havale vb.).</summary>
public record AssignSubscriptionRequest(
    Guid CompanyId,
    Guid PlanId,
    string BillingPeriod,
    DateTime? EndDate,
    decimal? PaidAmount,
    string? PaymentMethod);

/// <summary>Ne alınacağı: ya paket (PlanId + BillingPeriod) ya AI kredisi (CreditAmount: yüklenecek TL, KDV hariç).</summary>
public record CheckoutItemRequest(Guid? PlanId, string? BillingPeriod, decimal? CreditAmount);

/// <summary>Ödenecek tutarın dökümü; NetAmount, VatAmount ve TotalAmount TL'dir. Credits kredi yüklemede dolar.</summary>
public record CheckoutQuoteResponse(
    string Description,
    decimal ListPrice,
    string ListCurrency,
    decimal ExchangeRate,
    decimal NetAmount,
    decimal VatRate,
    decimal VatAmount,
    decimal TotalAmount,
    decimal? Credits = null);

public record StartCheckoutRequest(Guid? PlanId, string? BillingPeriod, decimal? CreditAmount, string Phone, string Address);

public record StartCheckoutResponse(Guid PaymentId, string IframeUrl, CheckoutQuoteResponse Quote);

public record CheckoutStatusResponse(string Status, string? Description, string? ErrorMessage);

/// <summary>PayTR Bildirim URL'sine gelen alanlar.</summary>
public record PayTrCallback(
    string MerchantOid,
    string Status,
    string TotalAmount,
    string Hash,
    string? TestMode,
    string? FailedReasonMessage,
    string? FailedReasonCode = null);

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
    string ReturnUrl,
    IReadOnlyList<PayTrBasketItem>? Basket = null,
    int MaxInstallment = 1,
    int TimeoutMinutes = 30);

/// <summary>PayTR formunda görünen sepet satırı; verilmezse ItemName tek satır yazılır.</summary>
public record PayTrBasketItem(string Name, decimal UnitPrice, int Quantity);

/// <summary>Ödemenin geçeceği PayTR mağazası: platformun kendi hesabı ya da müşterinin (mağazanın) hesabı.</summary>
public record PayTrAccount(string MerchantId, string MerchantKey, string MerchantSalt, bool IsTestMode)
{
    /// <summary>Anahtarlar loga yazılmasın.</summary>
    public override string ToString() => $"PayTR {MerchantId}";
}

/// <summary>Url: ödeme formunun adresi. Açılamadıysa null; Error PayTR'nin bildirdiği neden, ulaşılamadıysa o da null.</summary>
public record PayTrFormResult(string? Url, string? Error);

/// <summary>PayTR'deki başarılı ödeme (durum sorgusu): müşteriden çekilen tutar TL olarak.</summary>
public record PayTrPaymentState(decimal PaidAmount, bool IsTest);
