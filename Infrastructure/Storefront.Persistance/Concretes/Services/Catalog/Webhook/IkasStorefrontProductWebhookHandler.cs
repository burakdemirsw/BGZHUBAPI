using System.Collections.Generic;
using System.Linq;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Catalog.Webhook;

/// <summary>
/// ikas'ın ürün (<c>…/ikas/webhook/product/{token}</c>: store/product/created + updated) ve stok (<c>…/stock/…</c>: store/stock/…)
/// bildirimlerini Web Sitesi AI Asistanı'nın ürün dizinine verir; ürün ikas'tan kimliğiyle okunur. Adresler ikas'a ürün dizininin
/// taramasında API'den kaydedilir (<see cref="StorefrontWebhookSubscription"/>).
/// </summary>
public sealed class IkasStorefrontProductWebhookHandler(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontProductNoticeQueue queue) : StorefrontProductWebhookHandlerBase(referenceRepository, queue)
{
    /// <summary>Ürün dizininin ikas'a kaydettirdiği bildirim türleri.</summary>
    public static readonly IReadOnlyCollection<string> SubscribedResources =
        [ExtensionWebhookCodes.Resources.Product, ExtensionWebhookCodes.Resources.Stock];

    /// <inheritdoc />
    public override string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

    /// <inheritdoc />
    public override IReadOnlyCollection<string> Resources => SubscribedResources;

    /// <inheritdoc />
    protected override IEnumerable<StorefrontProductLookup?> ReadLookups(ExtensionWebhookContext context)
        => IkasWebhookData.ProductIds(context.Resource, context.Data)
            .Select(id => new StorefrontProductLookup(StorefrontProductLookupKind.ProductId, id));
}
