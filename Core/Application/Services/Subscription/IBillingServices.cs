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

    /// <summary>Şirkete verilen AI cevaplarını sayar (AI Sohbet, Soru &amp; Cevap, E-Ticaret AI Asistanı).</summary>
    public interface IAiAnswerCounter
    {
        Task<IReadOnlyList<AiAnswerDayCount>> GetDailyCountsAsync(Guid companyId, DateTime from, CancellationToken cancellationToken = default);
    }

    /// <summary>Aboneliği başlatır, uzatır, değiştirir. Ödeme kontrolü çağırandadır.</summary>
    public interface ISubscriptionLifecycleService
    {
        /// <summary>
        /// Aynı paketin süresi bitmemişse süreyi uzatır, yoksa yeni abonelik başlatır. Paket değişiyorsa eski paketin kalan
        /// günleri fiyat oranında yeni pakete gün olarak, kalan ek AI hakkı da olduğu gibi aktarılır. Aboneliğin Id'si döner.
        /// </summary>
        Task<Guid> ApplyPlanAsync(Guid companyId, Guid planId, string billingPeriod, DateTime? endDate = null, CancellationToken cancellationToken = default);

        /// <summary>Şirketin son aboneliğine ek AI cevabı yazar; aboneliğin Id'si döner.</summary>
        Task<Guid> AddExtraAnswersAsync(Guid companyId, int answerCount, CancellationToken cancellationToken = default);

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

    /// <summary>PayTR iFrame API.</summary>
    public interface IPayTrClient
    {
        bool IsConfigured { get; }

        /// <summary>Ödeme formunun adresini döner; form açılamazsa <c>PaymentFormUnavailable</c> fırlatır (neden loglanır).</summary>
        Task<string> CreateIframeUrlAsync(PayTrFormRequest request, CancellationToken cancellationToken = default);

        bool IsCallbackValid(PayTrCallback callback);
    }

    /// <summary>Ek AI paketleri tanımı.</summary>
    public interface IAiQuotaPackService
    {
        Task<List<AiQuotaPackResponse>> GetListAsync(bool onlyActive, CancellationToken cancellationToken = default);
        Task<AiQuotaPackResponse> SaveAsync(SaveAiQuotaPackRequest request, CancellationToken cancellationToken = default);
        Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
