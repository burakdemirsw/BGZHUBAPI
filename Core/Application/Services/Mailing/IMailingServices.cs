#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.Common;
using Application.DTOs.Mailing;

namespace Application.Services
{
    /// <summary>Mail şablonları: hazır metinler ve panelde yazılanlar.</summary>
    public interface IMailTemplateService
    {
        Task<List<MailTemplateResponse>> GetListAsync(CancellationToken cancellationToken = default);

        /// <summary>Hazır şablonun geçerli hâli (panelde değiştirildiyse o); kod bilinmiyorsa hata.</summary>
        Task<MailTemplateResponse> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
        Task SaveAsync(SaveMailTemplateRequest request, CancellationToken cancellationToken = default);
        Task RemoveAsync(RemoveMailTemplateRequest request, CancellationToken cancellationToken = default);
        MailPreviewResponse Preview(MailPreviewRequest request);

        /// <summary>Örnek bilgilerle hazırlanan maili yalnız kullanıcının kendi adresine gönderir.</summary>
        Task SendTestAsync(Guid userId, MailPreviewRequest request, CancellationToken cancellationToken = default);
    }

    /// <summary>Müşterilere toplu mail (yalnız Sistem Yöneticisi).</summary>
    public interface IMailCampaignService
    {
        Task<PagedResult<MailCampaignResponse>> GetPagedAsync(MailCampaignListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Taslağı kaydeder; gönderilmiş ya da zamanlanmış mail değiştirilemez.</summary>
        Task<Guid> SaveAsync(Guid userId, SaveMailCampaignRequest request, CancellationToken cancellationToken = default);

        /// <summary>Taslağı gönderime verir; alıcılar gönderim anında belirlenir.</summary>
        Task SendAsync(SendMailCampaignRequest request, CancellationToken cancellationToken = default);

        /// <summary>Zamanlanmış mail taslağa döner; gönderilmekte olan durur, gitmiş olanlar geri alınamaz.</summary>
        Task CancelAsync(Guid id, CancellationToken cancellationToken = default);

        /// <summary>Gönderilemeyen alıcıları yeniden kuyruğa alır.</summary>
        Task RetryFailedAsync(Guid id, CancellationToken cancellationToken = default);

        /// <summary>Yalnız taslak silinir; gönderilmiş mailin kaydı kalır.</summary>
        Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    }

    /// <summary>Toplu mailin alıcıları.</summary>
    public interface IMailAudienceService
    {
        Task<MailAudienceResponse> GetSummaryAsync(MailAudienceRequest request, CancellationToken cancellationToken = default);

        /// <summary>Mailin gideceği kişiler; adres başına bir kişi, listeden çıkanlar hariç.</summary>
        Task<List<MailAudienceMember>> GetMembersAsync(MailAudienceRequest request, CancellationToken cancellationToken = default);
    }

    /// <summary>Gönderim geçmişi ve listeden çıkma.</summary>
    public interface IMailDeliveryService
    {
        Task<PagedResult<MailDeliveryResponse>> GetPagedAsync(MailDeliveryListRequest request, CancellationToken cancellationToken = default);
        Task<MailUnsubscribeResponse> GetUnsubscribeStateAsync(Guid token, CancellationToken cancellationToken = default);
        Task<MailUnsubscribeResponse> SetUnsubscribedAsync(Guid token, bool isUnsubscribed, CancellationToken cancellationToken = default);
    }

    /// <summary>Uygulamanın kendiliğinden gönderdiği mailleri kuyruğa yazar.</summary>
    public interface IMailOutbox
    {
        /// <summary>
        /// Şirketin yöneticilerine yazar. Hata fırlatmaz (loglar): mail yazılamadı diye ödeme ya da abonelik işlemi bozulmaz. Çağıranın DbContext'ini
        /// kullanmaz. Kuyruğa yazılan mail sayısı döner.
        /// </summary>
        Task<int> EnqueueAsync(AccountMail mail, CancellationToken cancellationToken = default);

        /// <summary>Yalnız verilen kullanıcıya yazar; diğer kurallar aynıdır.</summary>
        Task<int> EnqueueAsync(UserMail mail, CancellationToken cancellationToken = default);

        /// <summary>Şirketin verilen kullanıcılarına yazar (uygulama bildirimleri); diğer kurallar aynıdır.</summary>
        Task<int> EnqueueAsync(CompanyUsersMail mail, CancellationToken cancellationToken = default);
    }

    /// <summary>Kullanıcının kendi hesabıyla ilgili mailler. Hata fırlatmaz; kayıt tamamlandıktan sonra çağrılır.</summary>
    public interface IUserMailer
    {
        /// <summary>Kendisi kayıt olan kullanıcıya; başlayan deneme de bu mailde yazar.</summary>
        Task WelcomeAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Şirkete bir yöneticinin eklediği kullanıcıya. Şifre mailde yazmaz.</summary>
        Task AddedToCompanyAsync(Guid userId, CancellationToken cancellationToken = default);
        Task PasswordChangedAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Hesaba art arda yanlış şifre girilip giriş bekletilince, hesabın sahibine. Seride bir kez çağrılır
        /// (<c>LoginFailure.IsFirstWait</c>); yalnız kuyruğa yazar, istek içinde mail gönderilmez.
        /// </summary>
        Task LoginAttemptsExceededAsync(Guid userId, TimeSpan wait, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// "AI krediniz yüklendi" maili. ISubscriptionMailer'da değildir: onu kredi servisi de (uyarı maili için) kullanır, burada
    /// ise kredi servisi okunur. Hata fırlatmaz; kayıt tamamlandıktan sonra çağrılır.
    /// </summary>
    public interface IAiCreditLoadMailer
    {
        /// <summary>Krediyi azaltan düzeltmede mail yazılmaz.</summary>
        Task LoadedAsync(Guid companyId, decimal creditUsd, CancellationToken cancellationToken = default);
    }

    /// <summary>Abonelik ve ödeme mailleri. Hata fırlatmaz; kayıt tamamlandıktan (commit) sonra çağrılır.</summary>
    public interface ISubscriptionMailer
    {
        /// <summary>Lisanslar başladı, uzadı ya da değişti; birlikte verilenler tek mailde yazılır.</summary>
        Task PlansAppliedAsync(IReadOnlyCollection<Guid> subscriptionIds, CancellationToken cancellationToken = default);
        Task CancelledAsync(Guid subscriptionId, CancellationToken cancellationToken = default);
        Task PaymentReceivedAsync(Guid paymentId, CancellationToken cancellationToken = default);

        /// <summary>Kartla ödeme tamamlanamadı; arka arkaya denemelerde günde bir kez yazılır.</summary>
        Task PaymentFailedAsync(Guid paymentId, CancellationToken cancellationToken = default);

        /// <summary>Sistem Yöneticisi müşterinin havale bildirimini reddetti; neden ödemenin ErrorMessage'ındadır.</summary>
        Task BankTransferRejectedAsync(Guid paymentId, CancellationToken cancellationToken = default);

        Task AiCreditAlertAsync(Guid companyId, byte alertLevel, AiCreditStatus status, CancellationToken cancellationToken = default);

        /// <summary>
        /// Otomatik yenileme yaklaşıyor: ne zaman, hangi karttan, yaklaşık ne kadar çekileceği. Bir dönemde bir kez yazılır (true:
        /// yazıldı).
        /// </summary>
        Task<bool> AutoRenewNoticeAsync(Guid subscriptionId, DateTime chargeDate, decimal approxAmount, string cardLast4, CancellationToken cancellationToken = default);

        /// <summary>Otomatik yenileme ödemesi reddedildi; yeniden denenecek. Neden ödemenin ErrorMessage'ındadır.</summary>
        Task AutoRenewFailedAsync(Guid paymentId, CancellationToken cancellationToken = default);

        /// <summary>Otomatik yenileme kapandı (deneme hakkı bitti, kart yok ya da lisans yenilenemiyor); lisans bitişinde biter.</summary>
        Task AutoRenewStoppedAsync(Guid subscriptionId, string reason, CancellationToken cancellationToken = default);

        /// <summary>Yeni başlayan deneme, yaklaşan bitiş ve dolan süre; her haber bir kez gider. Yazılan mail sayısı döner.</summary>
        Task<int> SendRemindersAsync(IReadOnlyCollection<int> reminderDays, CancellationToken cancellationToken = default);
    }
}
