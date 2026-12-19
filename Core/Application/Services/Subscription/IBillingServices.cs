#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.SubscriptionPayment;
using Domain.Entities;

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

    /// <summary>
    /// Ücretsiz uygulamalar: Lisanslar ekranında aylık ve yıllık fiyatı 0 yazılan aktif lisansların (<see cref="Plan.IsFree"/>)
    /// uygulamaları. Lisans gerekmez: bütün şirketlerde açıktır, abonelik bitince de durmaz (<see cref="ISubscriptionServiceGate"/>,
    /// <see cref="ISubscriptionOverviewService.CanUseAppAsync"/>). Liste bir dakika önbelleklenir.
    /// </summary>
    public interface IFreeAppService
    {
        Task<IReadOnlySet<string>> GetAppCodesAsync(CancellationToken cancellationToken = default);

        /// <summary>Lisans eklenince / değişince / silinince önbelleği boşaltır.</summary>
        void Invalidate();
    }

    /// <summary>Aboneliği başlatır, uzatır, değiştirir. Ödeme kontrolü çağırandadır.</summary>
    public interface ISubscriptionLifecycleService
    {
        /// <summary>
        /// Şirkete verilebilecek lisanslar. Seçilen yoksa, içlerinden biri başka bir seçilenin ya da şirketin süren lisansının
        /// içindeyse hata fırlatır: müşteri aynı uygulamaya iki kez ödemez.
        /// </summary>
        Task<List<Plan>> ResolvePlansAsync(Guid companyId, IReadOnlyCollection<Guid>? planIds, CancellationToken cancellationToken = default);

        /// <summary>
        /// Aynı lisansın süresi bitmemişse süreyi uzatır, yoksa yeni abonelik başlatır; şirketin başka uygulamalardaki lisansları
        /// sürer. Yeni lisansın içinde kalan lisanslar kapanır (ör. tek uygulamadan hepsine geçiş), kalan günleri fiyat oranında
        /// yeni lisansa gün olarak aktarılır. Aboneliğin Id'si döner.
        /// </summary>
        Task<Guid> ApplyPlanAsync(Guid companyId, Guid planId, string billingPeriod, DateTime? endDate = null, CancellationToken cancellationToken = default);

        /// <summary>Sistem Yöneticisi'nin lisans vermesi (havale vb. ödeme kaydıyla birlikte).</summary>
        Task AssignAsync(AssignSubscriptionRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Gün sayısı verilmiş deneme lisansı varsa yeni açılan şirkete başlatır.</summary>
        Task StartTrialIfConfiguredAsync(Guid companyId, CancellationToken cancellationToken = default);
    }

    /// <summary>Kartla ödeme: tutar hesabı, ödeme formu, PayTR bildirimi.</summary>
    public interface ISubscriptionCheckoutService
    {
        Task<CheckoutQuoteResponse> GetQuoteAsync(Guid userId, CheckoutItemRequest request, CancellationToken cancellationToken = default);
        Task<StartCheckoutResponse> StartAsync(Guid userId, StartCheckoutRequest request, string userIp, CancellationToken cancellationToken = default);
        Task<CheckoutStatusResponse> GetStatusAsync(Guid userId, Guid paymentId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Müşterinin havale bildirimi: sepet kartla ödemedeki gibi denetlenir, ödeme kaydı onay bekler (PENDING, yöntem
        /// <c>SubscriptionPaymentMethods.BankTransfer</c>). Aktif banka hesabı yoksa açılmaz.
        /// </summary>
        Task<BankTransferReportResponse> ReportBankTransferAsync(Guid userId, StartCheckoutRequest request, CancellationToken cancellationToken = default);

        /// <summary>Sistem Yöneticisi havaleyi onaylar: lisans / kredi kartla ödemedeki gibi tanımlanır, mailler gider.</summary>
        Task ApproveBankTransferAsync(Guid paymentId, CancellationToken cancellationToken = default);

        /// <summary>Sistem Yöneticisi havale bildirimini reddeder; ödeme başarısız olur, müşteriye nedeniyle mail gider.</summary>
        Task RejectBankTransferAsync(Guid paymentId, string? reason, CancellationToken cancellationToken = default);
        Task<List<SubscriptionPaymentResponse>> GetMyPaymentsAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>İmzası doğruysa bildirimi işler ve true döner; imza yanlışsa false. Aynı bildirim ikinci kez işlenmez.</summary>
        Task<bool> HandleCallbackAsync(PayTrCallback callback, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deneme ortamında ödemenin sonucu (PayTR bildiriminin yerine): başarılıysa lisans / kredi gerçek ödemedeki gibi
        /// tanımlanır ve mailler gider. Yalnız deneme ortamındaki kullanıcı, yalnız deneme ortamında açılmış ödeme için.
        /// </summary>
        Task<CheckoutStatusResponse> SimulateResultAsync(Guid userId, Guid paymentId, SimulatePaymentRequest request, CancellationToken cancellationToken = default);

        /// <summary>Deneme ortamında şirketin AI kredisini gerçek kullanım gibi harcar; azaldı / bitti haberleri gerçekteki gibi gider.</summary>
        Task<AiCreditStatus?> SimulateCreditUsageAsync(Guid userId, SimulateCreditUsageRequest request, CancellationToken cancellationToken = default);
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
