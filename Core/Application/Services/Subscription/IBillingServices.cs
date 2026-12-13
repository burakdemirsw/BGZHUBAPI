#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.SubscriptionPayment;

namespace Application.Services
{
    /// <summary>Şirketin abonelik durumu ve kullanımı (yalnız okur).</summary>
    public interface ISubscriptionOverviewService
    {
        Task<SubscriptionOverviewResponse> GetOverviewAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<SubscriptionStateResponse> GetStateAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kısıtlama (Billing:EnforceAccess) açıkken kullanıcının şirketi bu uygulamayı kullanabilir mi; kapalıyken her zaman
        /// true. Sonuç kısa süre önbelleklenir.
        /// </summary>
        Task<bool> CanUseAppAsync(Guid userId, string appCode, CancellationToken cancellationToken = default);
    }

    /// <summary>Aboneliği başlatır, uzatır, değiştirir. Ödeme kontrolü çağırandadır.</summary>
    public interface ISubscriptionLifecycleService
    {
        /// <summary>
        /// Aynı paketin süresi bitmemişse süreyi uzatır, yoksa yeni abonelik başlatır. Paket değişiyorsa eski paketin kalan
        /// günleri fiyat oranında yeni pakete gün olarak aktarılır. Aboneliğin Id'si döner.
        /// </summary>
        Task<Guid> ApplyPlanAsync(Guid companyId, Guid planId, string billingPeriod, DateTime? endDate = null, CancellationToken cancellationToken = default);

        /// <summary>Sistem Yöneticisi'nin paket ataması (havale vb. ödeme kaydıyla birlikte).</summary>
        Task AssignAsync(AssignSubscriptionRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Gün sayısı verilmiş deneme paketi varsa yeni açılan şirkete başlatır.</summary>
        Task StartTrialIfConfiguredAsync(Guid companyId, CancellationToken cancellationToken = default);
    }

    /// <summary>Kartla ödeme: tutar hesabı, ödeme formu, PayTR bildirimi.</summary>
    public interface ISubscriptionCheckoutService
    {
        Task<CheckoutQuoteResponse> GetQuoteAsync(CheckoutItemRequest request, CancellationToken cancellationToken = default);
        Task<StartCheckoutResponse> StartAsync(Guid userId, StartCheckoutRequest request, string userIp, CancellationToken cancellationToken = default);
        Task<CheckoutStatusResponse> GetStatusAsync(Guid userId, Guid paymentId, CancellationToken cancellationToken = default);
        Task<List<SubscriptionPaymentResponse>> GetMyPaymentsAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>İmzası doğruysa bildirimi işler ve true döner; imza yanlışsa false. Aynı bildirim ikinci kez işlenmez.</summary>
        Task<bool> HandleCallbackAsync(PayTrCallback callback, CancellationToken cancellationToken = default);
    }

    /// <summary>PayTR iFrame API. Hesabı çağıran verir: aboneliklerin hesabı ya da mağazanın kendi hesabı.</summary>
    public interface IPayTrClient
    {
        /// <summary>Verilen mağazanın hesabıyla ödeme formu açar; hata fırlatmaz, sonuçta nedeni döner.</summary>
        Task<PayTrFormResult> CreateFormAsync(PayTrAccount account, PayTrFormRequest request, CancellationToken cancellationToken = default);

        /// <summary>Bildirimin imzasını verilen mağazanın anahtarıyla doğrular.</summary>
        bool IsCallbackValid(PayTrAccount account, PayTrCallback callback);

        /// <summary>Ödeme numarasının başarılı ödemesini PayTR'ye sorar; yoksa ya da ulaşılamadıysa null.</summary>
        Task<PayTrPaymentState?> FindPaymentAsync(PayTrAccount account, string merchantOid, CancellationToken cancellationToken = default);
    }
}
