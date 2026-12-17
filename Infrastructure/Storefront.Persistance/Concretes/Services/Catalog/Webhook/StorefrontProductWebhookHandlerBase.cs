using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Catalog.Webhook;

/// <summary>
/// Sitenin ürün bildirimini Web Sitesi AI Asistanı'nın ürün dizinine veren işleyicilerin ortak kısmı. Bildirimdeki değerler dizine
/// yazılmaz; yalnız hangi ürünün değiştiği okunur (<see cref="ReadLookups"/>), ürün siteden alınır. Asistan o sitede açık değilse
/// bildirim yalnız kaydedilir.
/// </summary>
public abstract class StorefrontProductWebhookHandlerBase(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontProductNoticeQueue queue) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "Web Sitesi AI Asistanı";

    /// <inheritdoc />
    public abstract string ProviderCode { get; }

    /// <inheritdoc />
    public abstract IReadOnlyCollection<string> Resources { get; }

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        // Bildirim birden çok varyant taşıyabilir; aynı ürünün varyantları bir kez okunur.
        var lookups = ReadLookups(context).OfType<StorefrontProductLookup>().Distinct().ToList();
        if (lookups.Count == 0)
            return ExtensionWebhookHandleResult.NotHandled("bildirimde ürün numarası, stok kodu ya da barkod bulunamadı.");

        var targets = await referenceRepository.GetCatalogTargetsAsync([ProviderCode], context.CompanyId, cancellationToken);
        var target = targets.FirstOrDefault(t => t.CompanyExtensionId == context.CompanyExtensionId);
        if (target is null)
            return ExtensionWebhookHandleResult.NotHandled("asistan bu sitede açık değil.");

        foreach (var lookup in lookups)
            queue.Enqueue(new StorefrontProductNotice(target, lookup));
        return ExtensionWebhookHandleResult.Handled(
            lookups.Count == 1 ? "ürün güncelleme sırasına alındı." : $"{lookups.Count} ürün güncelleme sırasına alındı.");
    }

    /// <summary>Bildirimde değişen ürünler (sitenin ürün numarası, stok kodu ya da barkodu); okunamayan kayıt null döner.</summary>
    protected abstract IEnumerable<StorefrontProductLookup?> ReadLookups(ExtensionWebhookContext context);
}
