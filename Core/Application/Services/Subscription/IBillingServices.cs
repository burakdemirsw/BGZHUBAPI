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
        /// <param name="cardReturnUrl">
        /// Kart kaydedilerek ödemede PayTR'nin müşteriyi döndüreceği API adresi (sonuna ödeme numarası eklenir); API panele yönlendirir.
        /// </param>
        Task<StartCheckoutResponse> StartAsync(
            Guid userId, StartCheckoutRequest request, string userIp, string cardReturnUrl, CancellationToken cancellationToken = default);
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

        /// <summary>
        /// Otomatik yenileme: lisansın o günkü fiyatıyla (hediye çeki yok) ödeme kaydı açar ve şirketin kayıtlı kartından çeker.
        /// Başarılıysa süre kartla ödemedeki gibi uzar ve mailler gider; reddedilirse ödeme başarısız olur ve müşteriye yazılır.
        /// Lisans artık satılmıyorsa ya da başka lisansın içinde kaldıysa nedeniyle hata fırlatır (çekim denenmez).
        /// </summary>
        Task<RenewalChargeResult> ChargeRenewalAsync(Guid subscriptionId, CancellationToken cancellationToken = default);

        /// <summary>Lisansın bugünkü yenileme tutarı (KDV dahil TL); yenilenemiyorsa nedeniyle hata.</summary>
        Task<CheckoutQuoteResponse> QuoteRenewalAsync(Guid subscriptionId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Sonucu gelmeyen otomatik yenileme ödemesini PayTR'ye sorar: çekildiyse tamamlar; çekilmediyse ve giveUp verildiyse
        /// başarısız yazar. Sonuçlanan ödemede bir şey yapmaz.
        /// </summary>
        Task SettleRenewalAsync(Guid paymentId, bool giveUp, CancellationToken cancellationToken = default);
    }

    /// <summary>Şirketin otomatik yenileme için kayıtlı kartı (dbo.SubscriptionCards).</summary>
    public interface ISubscriptionCardService
    {
        /// <summary>Ekranda gösterilecek bilgiler; kart yoksa null.</summary>
        Task<SavedCardResponse?> GetAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>Çekim için kartın çözülmüş anahtarları; kart yoksa ya da anahtar çözülemezse null.</summary>
        Task<SubscriptionCardKeys?> GetKeysAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kartı kaydedilerek yapılan ödeme başarılı oldu: PayTR'deki kartı okur, şirkete yazar (eski kartın yerine geçer) ve verilen
        /// lisansların otomatik yenilemesini açar. Hata fırlatmaz: kart okunamazsa ödeme yine tamamdır, yalnız kart kaydedilmez.
        /// </summary>
        Task SaveFromPaymentAsync(
            Guid paymentId, string? utoken, IReadOnlyCollection<Guid> subscriptionIds, CancellationToken cancellationToken = default);

        /// <summary>Kartı PayTR'den ve bizden siler, şirketin bütün otomatik yenilemelerini kapatır (yalnız Şirket Yöneticisi).</summary>
        Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>Kayıtlı kartın çözülmüş anahtarları; yalnız çekim için kullanılır, loga yazılmaz.</summary>
    public record SubscriptionCardKeys(Guid CardId, Guid? UserId, string UToken, string CToken, string Last4, string? UserIp)
    {
        public override string ToString() => $"Kart **** {Last4}";
    }

    /// <summary>Lisansların otomatik yenilenmesi.</summary>
    public interface ISubscriptionAutoRenewService
    {
        /// <summary>Lisansın otomatik yenilemesini açar / kapatır (yalnız Şirket Yöneticisi; açmak için kayıtlı kart gerekir).</summary>
        Task SetAsync(Guid userId, Guid subscriptionId, bool isEnabled, CancellationToken cancellationToken = default);

        /// <summary>
        /// Arka plan işi: yaklaşan çekimi haber verir, zamanı gelen lisansı kayıtlı karttan yeniler, reddedileni günde bir yeniden
        /// dener, deneme hakkı biten ya da yenilenemeyen lisansın otomatik yenilemesini kapatır. İşlenen lisans sayısı döner.
        /// </summary>
        Task<int> RunAsync(SubscriptionAutoRenewOptions options, CancellationToken cancellationToken = default);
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

        /// <summary>
        /// Direkt API ödeme formu, kart saklamalı (store_card): imzalı alanlar döner, tarayıcı kart alanlarını ekleyip doğrudan PayTR'ye
        /// gönderir. Şirketin kayıtlı kartı varsa utoken verilir, yeni kart aynı kullanıcıya eklenir.
        /// </summary>
        PayTrDirectForm CreateCardStoreForm(PayTrAccount account, PayTrFormRequest request, string? utoken);

        /// <summary>Kullanıcının PayTR'de saklanan kartları; ulaşılamazsa null.</summary>
        Task<IReadOnlyList<PayTrStoredCard>?> ListCardsAsync(PayTrAccount account, string utoken, CancellationToken cancellationToken = default);

        /// <summary>Kartı PayTR'den siler; silindiyse (ya da zaten yoksa) true.</summary>
        Task<bool> DeleteCardAsync(PayTrAccount account, string utoken, string ctoken, CancellationToken cancellationToken = default);

        /// <summary>Kayıtlı karttan tekrarlayan ödeme (recurring_payment, Non3D). Hata fırlatmaz.</summary>
        Task<PayTrChargeResult> ChargeStoredCardAsync(
            PayTrAccount account, PayTrFormRequest request, string utoken, string ctoken, CancellationToken cancellationToken = default);
    }
}
