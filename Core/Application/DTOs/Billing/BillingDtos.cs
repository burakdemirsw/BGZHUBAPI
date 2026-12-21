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

/// <summary>dbo.SubscriptionPayments.PaymentMethod'un koda bakılan değerleri (ekranda da bu metin görünür).</summary>
public static class SubscriptionPaymentMethods
{
    /// <summary>
    /// Müşterinin bildirdiği havale: ödeme Sistem Yöneticisi onaylayana kadar PENDING kalır. Sistem Yöneticisi'nin elle girdiği
    /// havale de bu metni taşır ama hemen PAID yazılır.
    /// </summary>
    public const string BankTransfer = "Havale / EFT";

    /// <summary>Sistem Yöneticisi'nin onayını bekleyen ödeme mi (müşterinin bildirdiği, henüz sonuçlanmamış havale).</summary>
    public static bool AwaitsApproval(string? status, string? paymentMethod) =>
        status == SubscriptionPaymentStatuses.Pending && paymentMethod == BankTransfer;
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

/// <summary>Şirketin bir lisansı; süresi dolan lisans yenilenene kadar listede kalır.</summary>
/// <param name="PlanId">Aynı lisans yeniden alınınca süresi uzar.</param>
/// <param name="PlanCode">Lisansın ürün kodu.</param>
public record SubscriptionLicenceResponse(
    Guid PlanId,
    string PlanName,
    string State,
    string BillingPeriod,
    DateTime StartDate,
    DateTime EndDate,
    int DaysRemaining,
    List<string> AppCodes,
    string? PlanCode = null);

/// <summary>Abonelik ve Kredi ekranı: lisanslar, süreleri, kullanım ve ödeme için gereken bilgiler. Limitlerde 0 = sınırsız.</summary>
/// <param name="AppCodes">Süren lisansların açtığı uygulamalar.</param>
/// <param name="AiCredit">AI kredisi; AI kullanan lisansı ve yüklenmiş kredisi yoksa boş.</param>
/// <param name="CreditLoad">
/// Kredi yükleme kuralları; döviz kuru okunamadıysa boş. Kredi, AI kullanan lisansı süren ya da onu aynı sepette alan şirkete
/// satılır.
/// </param>
/// <param name="IsPaymentSimulation">Kullanıcı deneme ortamında: ödemeler PayTR'ye gitmez, kredi harcama araçları görünür.</param>
/// <param name="BankAccounts">Havaleyle ödemenin aktif banka hesapları; boşsa havaleyle ödenemez.</param>
public record SubscriptionOverviewResponse(
    string State,
    string? CompanyName,
    List<SubscriptionLicenceResponse> Licences,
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
    string? BillingAddress,
    bool IsPaymentSimulation = false,
    IReadOnlyList<SubscriptionBankAccountResponse>? BankAccounts = null);

/// <summary>Yan menüdeki lisans / kalan kredi ve Uygulamalar ekranı için kısa durum.</summary>
/// <param name="PlanName">Tek lisansta adı, birden çoğunda "3 lisans".</param>
/// <param name="EndDate">En yakın bitiş tarihi.</param>
public record SubscriptionStateResponse(
    string State, string? PlanName, DateTime? EndDate, int DaysRemaining, bool IsAiCreditLow, bool IsAiCreditExhausted,
    AiCreditStatus? AiCredit, List<string> AppCodes);

/// <summary>Sistem Yöneticisi'nin şirkete lisans vermesi; tutar verilirse ödeme kaydı da yazılır (havale vb.).</summary>
/// <param name="EndDate">Verilirse seçilen bütün lisansların bitişi olur.</param>
public record AssignSubscriptionRequest(
    Guid CompanyId,
    List<Guid> PlanIds,
    string BillingPeriod,
    DateTime? EndDate,
    decimal? PaidAmount,
    string? PaymentMethod);

/// <summary>
/// Sepet: lisanslar (PlanIds + hepsinin ödeme dönemi BillingPeriod), AI kredisi (CreditAmountUsd: yüklenecek tutar, KDV hariç
/// dolar) ya da ikisi birlikte. VoucherCode sepette kullanılan hediye çekidir (Lisanslar &gt; Hediye Çekleri).
/// </summary>
public record CheckoutItemRequest(List<Guid>? PlanIds, string? BillingPeriod, decimal? CreditAmountUsd, string? VoucherCode = null);

/// <summary>Sepetin satırı: lisans ya da AI kredisi. NetAmount satırın KDV hariç TL tutarıdır.</summary>
/// <param name="DiscountAmount">Hediye çekinin bu satıra düşen payı (KDV hariç TL); toplamı CheckoutDiscountResponse.Amount'tur.</param>
public record CheckoutLineResponse(
    string Name, decimal ListPrice, string? ProductCode, string ListCurrency, decimal NetAmount, decimal DiscountAmount = 0);

/// <summary>Sepette kullanılan hediye çeki.</summary>
/// <param name="DiscountType">SubscriptionVoucherTypes.</param>
/// <param name="DiscountValue">Oranda yüzde, tutarda Currency cinsinden.</param>
/// <param name="Amount">Sepetten düşen indirim, KDV hariç TL.</param>
public record CheckoutDiscountResponse(string Code, string DiscountType, decimal DiscountValue, string Currency, bool AppliesToCredit, decimal Amount);

/// <summary>
/// Ödenecek tutarın dökümü; NetAmount, VatAmount ve TotalAmount TL'dir. NetAmount satırların toplamından hediye çeki düşülmüş
/// hâlidir. Credits sepette kredi varsa dolar.
/// </summary>
/// <param name="ListPrice">Satırların ListCurrency cinsinden toplamı (indirimsiz).</param>
/// <param name="Lines">Alınan lisanslar ve AI kredisi.</param>
/// <param name="Discount">Hediye çeki; kullanılmadıysa boş.</param>
public record CheckoutQuoteResponse(
    string Description,
    decimal ListPrice,
    string ListCurrency,
    decimal ExchangeRate,
    decimal NetAmount,
    decimal VatRate,
    decimal VatAmount,
    decimal TotalAmount,
    IReadOnlyList<CheckoutLineResponse> Lines,
    decimal? Credits = null,
    CheckoutDiscountResponse? Discount = null);

public record StartCheckoutRequest(
    List<Guid>? PlanIds, string? BillingPeriod, decimal? CreditAmountUsd, string Phone, string Address, string? VoucherCode = null);

/// <param name="IsSimulation">Deneme ortamı: form açılmaz (IframeUrl boş), sonuç SubscriptionCheckout/simulate ile verilir.</param>
public record StartCheckoutResponse(Guid PaymentId, string IframeUrl, CheckoutQuoteResponse Quote, bool IsSimulation = false);

/// <summary>Müşterinin havale bildirimi: ödeme kaydı açıldı, Sistem Yöneticisi onaylayınca lisans / kredi tanımlanır.</summary>
public record BankTransferReportResponse(Guid PaymentId, CheckoutQuoteResponse Quote);

/// <summary>Havale bildiriminin reddi; Reason müşteriye giden mailde yazılır, boşsa varsayılan metin.</summary>
public record RejectBankTransferRequest(string? Reason);

/// <summary>Havaleyle ödemenin alındığı banka hesabı; Iban boşluksuz.</summary>
public record SubscriptionBankAccountResponse(Guid Id, string BankName, string AccountName, string Iban, bool IsActive);

/// <summary>Kayıtlı hesabın Id'si verilir, yeni hesapta boş.</summary>
public record SubscriptionBankAccountInput(Guid? Id, string? BankName, string? AccountName, string? Iban, bool IsActive);

/// <summary>Banka hesaplarının tamamı; listede olmayan kayıtlı hesap silinir, sıra listedeki sıradır.</summary>
public record SaveSubscriptionBankAccountsRequest(List<SubscriptionBankAccountInput>? Accounts);

/// <summary>Deneme ortamında ödemenin sonucu; FailureReason reddedilen ödemede müşteriye gösterilen neden.</summary>
public record SimulatePaymentRequest(bool IsSuccess, string? FailureReason);

/// <summary>Deneme ortamında AI kredisinin harcanması: LOW uyarı sınırının altına indirir, ALL bitirir.</summary>
public record SimulateCreditUsageRequest(string Level);

/// <summary>SimulateCreditUsageRequest.Level</summary>
public static class SimulatedCreditUsageLevels
{
    public const string Low = "LOW";
    public const string All = "ALL";

    public static bool IsValid(string? level) => level is Low or All;
}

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
