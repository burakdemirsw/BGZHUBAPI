using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;

namespace Extension.Persistance.Concretes.Services.Webhook;

/// <summary>
/// ikas'ın bildirimlerini mağazaya API'den kaydeder (<c>saveWebhook</c>). Adresteki tür ikas kapsamlarına çevrilir: yeni sipariş
/// (order-created), değişen sipariş (order), ürün (product) ve stok (stock) kendi adresine gelir. ikas kapsam başına tek adres tutar ve
/// adresler bağlantının bütün uygulamalarında ortaktır: eşleme uygulamaya göre değişmez. Zaten aynı adrese kayıtlı kapsam yeniden
/// gönderilmez; kayıttan sonra liste yeniden okunup doğrulanır.
/// </summary>
public sealed class IkasWebhookSubscriber(IIkasService ikasService) : IExtensionWebhookSubscriber
{
    private static readonly IReadOnlyDictionary<string, string[]> ScopesByResource =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [ExtensionWebhookCodes.Resources.OrderCreated] = ["store/order/created"],
            [ExtensionWebhookCodes.Resources.Order] = ["store/order/updated"],
            [ExtensionWebhookCodes.Resources.Product] = ["store/product/created", "store/product/updated"],
            [ExtensionWebhookCodes.Resources.Stock] = ["store/stock/created", "store/stock/updated"],
        };

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

    /// <inheritdoc />
    public async Task SubscribeAsync(Guid companyId, IReadOnlyCollection<ExtensionWebhookEndpoint> endpoints, CancellationToken cancellationToken = default)
    {
        var wanted = endpoints
            .SelectMany(e => ScopesByResource.GetValueOrDefault(e.Resource, []).Select(scope => (Scope: scope, e.Endpoint)))
            .ToList();
        if (wanted.Count == 0)
            return;

        var existing = await ikasService.ListWebhooksAsync(companyId, cancellationToken);
        var missing = wanted.Where(w => !IsRegistered(existing, w.Scope, w.Endpoint)).ToList();
        if (missing.Count == 0)
            return;

        foreach (var group in missing.GroupBy(w => w.Endpoint))
            await ikasService.SaveWebhookAsync(companyId, group.Select(w => w.Scope).ToList(), group.Key, cancellationToken);

        var saved = await ikasService.ListWebhooksAsync(companyId, cancellationToken);
        var rejected = missing.Where(w => !IsRegistered(saved, w.Scope, w.Endpoint)).Select(w => w.Scope).ToList();
        if (rejected.Count > 0)
            throw new InvalidOperationException($"ikas şu bildirimleri kaydetmedi: {string.Join(", ", rejected)}.");
    }

    private static bool IsRegistered(List<IkasWebhook> webhooks, string scope, string endpoint)
        => webhooks.Any(w => string.Equals(w.Scope, scope, StringComparison.OrdinalIgnoreCase)
                             && string.Equals(w.Endpoint.TrimEnd('/'), endpoint, StringComparison.Ordinal));
}
