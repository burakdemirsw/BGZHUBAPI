using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.MailSetting;

namespace Application.Services
{
    /// <summary>
    /// Mail ayarları CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IMailSettingService
    {
        Task<List<MailSettingResponse>> GetAllAsync();
        Task<MailSettingResponse> GetByIdAsync(Guid id);
        Task<MailSettingResponse> CreateAsync(CreateMailSettingRequest request);
        Task UpdateAsync(Guid id, UpdateMailSettingRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Belirtilen mail ayarı üzerinden mail gönderir.
        /// </summary>
        Task<SendMailResponse> SendMailAsync(SendMailRequest request);

        /// <summary>
        /// Varsayılan hesaptan (IsFirst) tek alıcıya mail gönderir; ek ve yanıt adresi taşıyabilir. Yalnız uygulamanın
        /// kendi servisleri kullanır, HTTP ucu yoktur.
        /// </summary>
        Task<SendMailResponse> SendFromDefaultAsync(OutgoingMail mail, CancellationToken cancellationToken = default);

        // ══════════════════════════════════════════════════════════════════════════════
        // TEMPLATE MAIL METOTLARI
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Kayıt hoş geldin maili gönderir.</summary>
        Task<SendMailResponse> SendRegisterMailAsync(SendRegisterMailRequest request);

        /// <summary>Ticimax sipariş alındı bildirimi gönderir.</summary>
        Task<SendMailResponse> SendOrderReceivedMailAsync(SendOrderReceivedMailRequest request);

        /// <summary>Talep alındı bildirimi gönderir.</summary>
        Task<SendMailResponse> SendRequestReceivedMailAsync(SendRequestReceivedMailRequest request);

        /// <summary>Sosyal medya hesabı bağlandı bildirimi gönderir.</summary>
        Task<SendMailResponse> SendSocialMediaConnectedMailAsync(SendSocialMediaConnectedMailRequest request);

        /// <summary>Entegrasyon hesabı bağlandı bildirimi gönderir.</summary>
        Task<SendMailResponse> SendIntegrationConnectedMailAsync(SendIntegrationConnectedMailRequest request);

        /// <summary>Abonelik değiştirildi bildirimi gönderir.</summary>
        Task<SendMailResponse> SendSubsChangedMailAsync(SendSubsChangedMailRequest request);

        /// <summary>Abonelik iptal edildi bildirimi gönderir.</summary>
        Task<SendMailResponse> SendSubsCancelledMailAsync(SendSubsCancelledMailRequest request);

        /// <summary>Ödeme başarıyla alındı bildirimi gönderir.</summary>
        Task<SendMailResponse> SendPaymentReceivedMailAsync(SendPaymentReceivedMailRequest request);
    }
}
