using System;
using System.Collections.Generic;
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

        /// <summary>
        /// Adresleri sitenin API'sinden kaydeden sağlayıcıda (ikas) istenen türlerin adreslerini siteye kaydeder; adres anahtarı yoksa
        /// oluşturur. Adresler dış API adresiyle kurulur (yerel API'den çağrılsa da canlının adresi). Bağlantı şirketin değilse,
        /// sağlayıcı adres kaydetmiyorsa ya da site kaydı reddederse hata fırlatır. Aynı adres kayıtlıysa siteye yeniden gönderilmez.
        /// </summary>
        /// <param name="companyId">Bağlantının şirketi; bağlantı bu şirketin değilse bulunamadı.</param>
        /// <param name="companyExtensionId">Şirketin eklenti bağlantısı (ör. ikas mağazası).</param>
        /// <param name="resources">Adresteki türler (order, product, stock); sağlayıcının desteklemediği tür atlanır.</param>
        /// <param name="cancellationToken">İptal.</param>
        Task SubscribeAsync(Guid companyId, Guid companyExtensionId, IReadOnlyCollection<string> resources, CancellationToken cancellationToken = default);
    }
}
