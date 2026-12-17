using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Persistance.Concretes.Services.Attribution;
using Storefront.Persistance.Concretes.Services.TransferFollowUp;

namespace Storefront.Persistance.Concretes.Services.Catalog.Webhook;

/// <summary>
/// Adresleri sitenin API'sinden bizim kaydettiğimiz sitede (ikas) Web Sitesi AI Asistanı'nın beklediği bildirimleri siteye kaydeder:
/// ürün ve stok (ürün dizini), değişen sipariş (havale takibi, satış raporu), yeni sipariş (satış raporu). Ürün dizininin taraması
/// başlarken çağrılır, böylece asistanı açılan site ve önceden açık siteler kendiliğinden kaydedilir; kayıtlıysa yalnız kontrol edilir
/// (tek istek). Kayıt yapılamazsa asistan bildirimsiz çalışmayı sürdürür (tarama ve havale kontrolü zamanlanmış işlerdedir), hata loglanır.
/// Ticimax'te adresleri firma kendi paneline girer; burada bir şey yapılmaz.
/// </summary>
public sealed class StorefrontWebhookSubscription(IExtensionWebhookService webhookService, ILogger<StorefrontWebhookSubscription> logger)
{
    /// <summary>Asistanın ikas'tan beklediği bildirim türleri: işleyicilerinin türlerinin birleşimi.</summary>
    public static readonly IReadOnlyCollection<string> IkasResources = IkasStorefrontProductWebhookHandler.SubscribedResources
        .Concat(IkasStorefrontPaymentWebhookHandler.SubscribedResources)
        .Concat(IkasStorefrontAttributionWebhookHandler.SubscribedResources)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Sitenin adresleri bizim kaydettiğimiz sağlayıcıdaysa adresleri kaydeder ya da kayıtlı olduğunu doğrular; hata fırlatmaz.</summary>
    public async Task EnsureAsync(StorefrontCatalogTarget target, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(target.ProviderCode, ExtensionWebhookCodes.Providers.Ikas, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            await webhookService.SubscribeAsync(target.CompanyId, target.CompanyExtensionId, IkasResources, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Web Sitesi AI Asistanı'nın bildirim adresleri siteye kaydedilemedi; site bildirimsiz taranmaya devam eder. Extension={ExtensionId}, Provider={Provider}",
                target.CompanyExtensionId, target.ProviderCode);
        }
    }
}
