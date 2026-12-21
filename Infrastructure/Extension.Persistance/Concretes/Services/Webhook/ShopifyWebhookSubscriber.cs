#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Shopify'ın bildirimlerini mağazaya API'den kaydeder (<c>webhookSubscriptionCreate</c>). Adresteki tür Shopify konularına (topic)
/// çevrilir: yeni sipariş (order-created → <c>ORDERS_CREATE</c>), değişen ya da iptal edilen sipariş (order → <c>ORDERS_UPDATED</c>,
/// <c>ORDERS_CANCELLED</c>), ürün (product → <c>PRODUCTS_CREATE</c>, <c>PRODUCTS_UPDATE</c>) ve stok (stock →
/// <c>INVENTORY_LEVELS_UPDATE</c>). Adresler bağlantının bütün uygulamalarında ortaktır: eşleme uygulamaya göre değişmez. Aynı konu ve
/// adres kayıtlıysa yeniden gönderilmez; kayıttan sonra liste yeniden okunup doğrulanır.
/// </summary>
/// <remarks>
/// Adres alanı Shopify 2025-10'da <c>uri</c> oldu, eskisi (<c>callbackUrl</c>, <c>endpoint</c>) kaldırılmak üzere; bağlantının sürümü
/// firmanın yazdığı sürümdür (<c>api_version</c>): önce yenisi denenir, Shopify alanı tanımazsa eskisiyle yeniden gönderilir. Özel
/// uygulamanın izinleri: siparişler için read_orders, ürünler için read_products, stok için read_inventory.
/// </remarks>
public sealed class ShopifyWebhookSubscriber(IShopifyService shopifyService) : IExtensionWebhookSubscriber
{
    private const int PageSize = 100;
    private const int MaxPages = 5;
    private const string Format = "JSON";

    /// <summary>Hata metninin başına yazılır: kayıt çoğu zaman uygulamanın izni eksik olduğu için reddedilir.</summary>
    private const string PermissionHint =
        "Shopify özel uygulamanızda read_orders, read_products ve read_inventory izinlerinin açık olduğundan emin olun.";

    private static readonly IReadOnlyDictionary<string, string[]> TopicsByResource =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [ExtensionWebhookCodes.Resources.OrderCreated] = ["ORDERS_CREATE"],
            [ExtensionWebhookCodes.Resources.Order] = ["ORDERS_UPDATED", "ORDERS_CANCELLED"],
            [ExtensionWebhookCodes.Resources.Product] = ["PRODUCTS_CREATE", "PRODUCTS_UPDATE"],
            [ExtensionWebhookCodes.Resources.Stock] = ["INVENTORY_LEVELS_UPDATE"],
        };

    private const string ListQuery = """
        query BgzhubWebhooks($first: Int!, $after: String) {
          webhookSubscriptions(first: $first, after: $after) {
            nodes { topic uri }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    /// <summary>2025-10'dan eski sürümler: adres <c>endpoint</c>'tedir.</summary>
    private const string LegacyListQuery = """
        query BgzhubWebhooks($first: Int!, $after: String) {
          webhookSubscriptions(first: $first, after: $after) {
            nodes { topic endpoint { __typename ... on WebhookHttpEndpoint { callbackUrl } } }
            pageInfo { hasNextPage endCursor }
          }
        }
        """;

    private const string CreateMutation = """
        mutation BgzhubWebhookCreate($topic: WebhookSubscriptionTopic!, $subscription: WebhookSubscriptionInput!) {
          webhookSubscriptionCreate(topic: $topic, webhookSubscription: $subscription) {
            webhookSubscription { id }
            userErrors { field message }
          }
        }
        """;

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Shopify;

    /// <inheritdoc />
    public async Task SubscribeAsync(Guid companyId, IReadOnlyCollection<ExtensionWebhookEndpoint> endpoints, CancellationToken cancellationToken = default)
    {
        var wanted = endpoints
            .SelectMany(e => TopicsByResource.GetValueOrDefault(e.Resource, []).Select(topic => (Topic: topic, Endpoint: e.Endpoint.TrimEnd('/'))))
            .Distinct()
            .ToList();
        if (wanted.Count == 0)
            return;

        try
        {
            var existing = await ListAsync(companyId, cancellationToken);
            var missing = wanted.Where(w => !IsRegistered(existing, w.Topic, w.Endpoint)).ToList();
            if (missing.Count == 0)
                return;

            var messages = new List<string>();
            foreach (var (topic, endpoint) in missing)
                messages.AddRange(await CreateAsync(companyId, topic, endpoint, cancellationToken));

            var saved = await ListAsync(companyId, cancellationToken);
            var rejected = missing.Where(w => !IsRegistered(saved, w.Topic, w.Endpoint)).Select(w => w.Topic).ToList();
            if (rejected.Count > 0)
            {
                var detail = messages.Count > 0 ? $" Shopify'ın cevabı: {string.Join(" ", messages.Distinct())}" : string.Empty;
                throw new InvalidOperationException($"Shopify şu bildirimleri kaydetmedi: {string.Join(", ", rejected)}. {PermissionHint}{detail}");
            }
        }
        catch (AppException ex)
        {
            // Bağlantı ya da izin hatası: çağıran sitenin adıyla "kaydedilemedi" der (EXTENSION_037).
            throw new InvalidOperationException($"{PermissionHint} {ex.Message}", ex);
        }
    }

    /// <summary>Uygulamanın mağazadaki bildirim kayıtları (konu, adres).</summary>
    private async Task<List<(string Topic, string Url)>> ListAsync(Guid companyId, CancellationToken cancellationToken)
    {
        try
        {
            return await ListAsync(companyId, ListQuery, cancellationToken);
        }
        catch (AppException ex) when (MentionsUri(ex))
        {
            return await ListAsync(companyId, LegacyListQuery, cancellationToken);
        }
    }

    private async Task<List<(string Topic, string Url)>> ListAsync(Guid companyId, string query, CancellationToken cancellationToken)
    {
        var result = new List<(string Topic, string Url)>();
        string? after = null;
        for (var page = 1; page <= MaxPages; page++)
        {
            var data = await shopifyService.QueryAsync<ListData>(companyId, query, new { first = PageSize, after }, cancellationToken);
            foreach (var node in data.WebhookSubscriptions?.Nodes ?? [])
            {
                var url = node.Uri ?? node.Endpoint?.CallbackUrl;
                if (!string.IsNullOrWhiteSpace(node.Topic) && !string.IsNullOrWhiteSpace(url))
                    result.Add((node.Topic, url.Trim().TrimEnd('/')));
            }

            after = data.WebhookSubscriptions?.PageInfo?.EndCursor;
            if (data.WebhookSubscriptions?.PageInfo?.HasNextPage != true || after is null)
                break;
        }

        return result;
    }

    /// <summary>Konuyu adrese kaydeder; Shopify'ın reddetme nedenlerini (userErrors) döner.</summary>
    private async Task<List<string>> CreateAsync(Guid companyId, string topic, string endpoint, CancellationToken cancellationToken)
    {
        CreateData data;
        try
        {
            data = await shopifyService.MutateAsync<CreateData>(
                companyId, CreateMutation, new { topic, subscription = new { uri = endpoint, format = Format } }, cancellationToken);
        }
        catch (AppException ex) when (MentionsUri(ex))
        {
            data = await shopifyService.MutateAsync<CreateData>(
                companyId, CreateMutation, new { topic, subscription = new { callbackUrl = endpoint, format = Format } }, cancellationToken);
        }

        return (data.WebhookSubscriptionCreate?.UserErrors ?? [])
            .Select(e => e.Message?.Trim())
            .OfType<string>()
            .Where(m => m.Length > 0)
            .ToList();
    }

    private static bool IsRegistered(List<(string Topic, string Url)> webhooks, string topic, string endpoint)
        => webhooks.Any(w => string.Equals(w.Topic, topic, StringComparison.OrdinalIgnoreCase)
                             && string.Equals(w.Url, endpoint, StringComparison.Ordinal));

    /// <summary>Shopify <c>uri</c> alanını tanımadı (2025-10'dan eski sürüm).</summary>
    private static bool MentionsUri(AppException ex) => Regex.IsMatch(ex.Message, @"\buri\b", RegexOptions.IgnoreCase);

    private sealed record ListData(Connection? WebhookSubscriptions);
    private sealed record Connection(List<Node>? Nodes, PageInfo? PageInfo);
    private sealed record Node(string? Topic, string? Uri, EndpointNode? Endpoint);
    private sealed record EndpointNode(string? CallbackUrl);
    private sealed record PageInfo(bool HasNextPage, string? EndCursor);

    private sealed record CreateData(CreatePayload? WebhookSubscriptionCreate);
    private sealed record CreatePayload(List<UserError>? UserErrors);
    private sealed record UserError(string? Message);
}
