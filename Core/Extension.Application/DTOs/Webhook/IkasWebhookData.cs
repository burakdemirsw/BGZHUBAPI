using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Extension.Domain.Entities;

namespace Extension.Application.DTOs.Webhook
{
    /// <summary>
    /// ikas bildiriminin verisinden alan okuma. ikas gövdenin <c>data</c>'sına kaydın kendisini koyar (sipariş, ürün ya da stok kaydı,
    /// alan adları Admin API'dekilerle aynı); gövdeyi belgelemediği için <c>WebhookRequestReader</c> veriyi metin de nesne de olsa açar.
    /// ikas kimlikleri GUID'dir: GUID olmayan değer kimlik sayılmaz (başka bir alanın değeri okunmuş olabilir).
    /// </summary>
    public static class IkasWebhookData
    {
        /// <summary>Siparişin numarası (<c>orderNumber</c>); yoksa null.</summary>
        public static string? OrderNumber(JsonObject? data) => ExtensionWebhookData.FindText(data, "orderNumber");

        /// <summary>Siparişin ikas kimliği (<c>id</c>); GUID değilse null.</summary>
        public static string? OrderId(JsonObject? data) => AsId(ExtensionWebhookData.FindText(data, "id"));

        /// <summary>Siparişin müşterisinin ikas kimliği (<c>customerId</c>, yoksa <c>customer.id</c>); GUID değilse null.</summary>
        public static string? CustomerId(JsonObject? data)
            => AsId(ExtensionWebhookData.FindText(data, "customerId"))
               ?? AsId(ExtensionWebhookData.FindText(Records(data).FirstOrDefault()?["customer"] as JsonObject, "id"));

        /// <summary>Siparişin ödenecek toplamı (<c>totalFinalPrice</c>); okunamazsa null.</summary>
        public static decimal? OrderTotal(JsonObject? data)
            => decimal.TryParse(ExtensionWebhookData.FindText(data, "totalFinalPrice"), NumberStyles.Float, CultureInfo.InvariantCulture, out var total)
                ? total
                : null;

        /// <summary>Alanın metni (<c>status</c>, <c>orderPackageStatus</c>, <c>orderPaymentStatus</c> …); yoksa null.</summary>
        public static string? Text(JsonObject? data, string field) => ExtensionWebhookData.FindText(data, field);

        /// <summary>
        /// Bildirimdeki ürünlerin ikas kimlikleri, tekrarsız: ürün bildiriminde (<c>product</c>) kaydın <c>id</c>'si, stok bildiriminde
        /// (<c>stock</c>) varyantın ürünü <c>productId</c>. Başka türde boş döner.
        /// </summary>
        public static IReadOnlyList<string> ProductIds(string resource, JsonObject? data)
        {
            var field = string.Equals(resource, ExtensionWebhookCodes.Resources.Product, StringComparison.OrdinalIgnoreCase) ? "id"
                : string.Equals(resource, ExtensionWebhookCodes.Resources.Stock, StringComparison.OrdinalIgnoreCase) ? "productId"
                : null;
            if (field is null)
                return [];

            return Records(data)
                .Select(r => AsId(ExtensionWebhookData.FindText(r, field)))
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static IReadOnlyList<JsonObject> Records(JsonObject? data) => ExtensionWebhookData.Records(data);

        private static string? AsId(string? value) => Guid.TryParse(value, out _) ? value!.Trim() : null;
    }
}
