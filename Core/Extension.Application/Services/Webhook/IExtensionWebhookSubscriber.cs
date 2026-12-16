using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;

namespace Extension.Application.Services.Webhook
{
    /// <summary>
    /// Bildirim adreslerini sitenin API'sinden kaydeden sağlayıcı (ikas: <c>saveWebhook</c>). Kullanıcı sitede bir şey girmez;
    /// <see cref="IExtensionWebhookService.SubscribeAsync"/> adresleri kurar ve buraya verir. Yeni sağlayıcı = bu arayüz +
    /// <c>ExtensionWebhookCodes.AutoRegisteredProviders</c> kaydı.
    /// </summary>
    public interface IExtensionWebhookSubscriber
    {
        /// <summary>Sağlayıcı (<c>ExtensionWebhookCodes.Providers</c>).</summary>
        string ProviderCode { get; }

        /// <summary>
        /// Adresleri sitede kaydeder; aynı adres kayıtlıysa yeniden göndermez. Site kaydı reddederse ya da okunamazsa hata fırlatır
        /// (metni kullanıcıya gösterilebilir).
        /// </summary>
        Task SubscribeAsync(Guid companyId, IReadOnlyCollection<ExtensionWebhookEndpoint> endpoints, CancellationToken cancellationToken = default);
    }
}
