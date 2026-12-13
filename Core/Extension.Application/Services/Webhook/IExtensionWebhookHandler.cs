using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;

namespace Extension.Application.Services.Webhook
{
    /// <summary>
    /// Bir uygulamanın eklenti bildirimini alması (ör. E-Ticaret SMS → Ticimax sipariş bildirimi). Uygulama kendi
    /// katmanında uygular ve DI'a kaydeder; aynı türe birden çok uygulama bağlanabilir. Bildirim kısa sürede yanıtlanmalı:
    /// uzun iş kuyruğa alınır.
    /// </summary>
    public interface IExtensionWebhookHandler
    {
        /// <summary>Uygulamanın adı (kayıtta ve yanıtta görünür).</summary>
        string AppName { get; }

        /// <summary>Sağlayıcı (<c>ExtensionWebhookCodes.Providers</c>).</summary>
        string ProviderCode { get; }

        /// <summary>Uygulamanın aldığı bildirim türleri (<c>ExtensionWebhookCodes.Resources</c>).</summary>
        IReadOnlyCollection<string> Resources { get; }

        Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default);
    }
}
