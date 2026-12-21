using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Extension.Application.DTOs.Marketplace;

namespace OrderSms.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Shopify sipariş bildiriminin (<c>orders/create</c>, <c>orders/updated</c>) gövdesinden durumu hesaplamaya yetecek sipariş. Gövde
/// Admin REST sipariş kaydıdır (alan adları alt çizgili: <c>financial_status</c>, <c>fulfillment_status</c> …); burada GraphQL'deki
/// adlara çevrilir ki durum <see cref="Sources.ShopifyOrderSmsStatus"/>'ın tek kuralıyla bulunsun. Telefon, adres, tutar ve kargo
/// okunmaz: SMS açılırken sipariş siteden yeniden okunur.
/// </summary>
internal static class ShopifyOrderSmsWebhookOrder
{
    private const string OrderGidPrefix = "gid://shopify/Order/";

    /// <summary>REST'teki gönderim durumlarının GraphQL karşılığı (<c>displayFulfillmentStatus</c>); boşsa hazırlanmamış.</summary>
    private static readonly IReadOnlyDictionary<string, string> FulfillmentStatuses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["fulfilled"] = ShopifyOrderStatusKeys.Fulfilled,
        ["partial"] = ShopifyOrderStatusKeys.PartiallyFulfilled,
        ["unfulfilled"] = ShopifyOrderStatusKeys.Unfulfilled,
        ["restocked"] = "RESTOCKED",
    };

    /// <summary>Gövdedeki sipariş; numara yoksa null.</summary>
    public static ShopifySiteOrder? Read(JsonObject? data)
    {
        if (data is null)
            return null;

        var number = Text(data, "name")?.TrimStart('#').Trim() is { Length: > 0 } name ? name : Text(data, "order_number");
        if (number is null)
            return null;

        var fulfillment = Text(data, "fulfillment_status");
        return new ShopifySiteOrder(
            Text(data, "admin_graphql_api_id") ?? (Text(data, "id") is { } id ? OrderGidPrefix + id : string.Empty),
            number,
            Date(data, "processed_at") ?? Date(data, "created_at"),
            Date(data, "cancelled_at"),
            Text(data, "financial_status")?.ToUpperInvariant(),
            fulfillment is null ? null : FulfillmentStatuses.GetValueOrDefault(fulfillment, fulfillment.ToUpperInvariant()),
            Text(data, "source_name"),
            null,
            null,
            null,
            Strings(data["payment_gateway_names"]),
            0m,
            0m,
            0m,
            null,
            [],
            Packages(data["fulfillments"]));
    }

    /// <summary>Gönderiler: teslim edildi mi kargonun bildirdiği durumdan (<c>shipment_status</c>) okunur.</summary>
    private static IReadOnlyList<ShopifySiteOrderPackage> Packages(JsonNode? node)
        => node is JsonArray items
            ? items.OfType<JsonObject>()
                .Select(f => new ShopifySiteOrderPackage(
                    Text(f, "tracking_company"),
                    Text(f, "tracking_number"),
                    Text(f, "tracking_url"),
                    string.Equals(Text(f, "shipment_status"), "delivered", StringComparison.OrdinalIgnoreCase)))
                .ToList()
            : [];

    private static IReadOnlyList<string> Strings(JsonNode? node)
        => node is JsonArray items ? items.Select(Text).OfType<string>().ToList() : [];

    private static DateTimeOffset? Date(JsonObject data, string field)
        => DateTimeOffset.TryParse(Text(data, field), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static string? Text(JsonObject data, string field) => Text(data[field]);

    private static string? Text(JsonNode? node)
    {
        if (node is not JsonValue value)
            return null;

        var text = value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.Number => value.ToJsonString(),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
