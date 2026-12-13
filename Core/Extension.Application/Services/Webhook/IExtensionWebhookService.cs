using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;

namespace Extension.Application.Services.Webhook
{
    /// <summary>
    /// Eklentilerden gelen bildirimler (webhook). Adres sağlayıcı + tür + gizli anahtar taşır
    /// (<c>api/integrations/ticimax/webhook/order/{token}</c>); bildirim kaydedilir ve o türü işleyen uygulamalara
    /// (<see cref="IExtensionWebhookHandler"/>) dağıtılır.
    /// </summary>
    public interface IExtensionWebhookService
    {
        /// <summary>
        /// Bildirimi doğrular, kaydeder ve uygulamalara dağıtır. Adres bilinmiyorsa bulunamadı, anahtar ya da gelen kullanıcı
        /// adı / şifre hatalıysa yetkisiz hatası fırlatır.
        /// </summary>
        Task<ExtensionWebhookAckResponse> ReceiveAsync(ExtensionWebhookRequest request, CancellationToken cancellationToken = default);

        /// <summary>Bağlantının bildirim bilgisi; kullanıcı bağlantının şirketine erişemiyorsa yetkisiz.</summary>
        Task<ExtensionWebhookInfoResponse> GetInfoAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Anahtarı ve kullanıcı adını (yoksa) oluşturur, yeni şifre verir; eski şifre 24 saat daha kabul edilir. Anahtar
        /// ve kullanıcı adı ilk seferden sonra değişmez (sitedeki adresler bozulmaz).
        /// </summary>
        Task<ExtensionWebhookCredentialsResponse> GenerateCredentialsAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default);
    }
}
