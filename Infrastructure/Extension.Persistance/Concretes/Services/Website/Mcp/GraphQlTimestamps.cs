using System;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Domain.Exceptions;

namespace Extension.Persistance.Concretes.Services.Website.Mcp;

/// <summary>
/// İkas'ın milisaniye tarihleri ile modelin okuyup yazabildiği Türkiye saati arasında çevirir. Milisaniyeyi model hesaplarsa
/// yanlış güne düşer; bu yüzden isteğe "date:2026-12-14" yazar, yanıtta da tarihi okur.
/// </summary>
internal static class GraphQlTimestamps
{
    private const string RequestPrefix = "date:";
    private const string ResponseFormat = "yyyy-MM-dd HH:mm:ss";

    private static readonly string[] RequestFormats = ["yyyy-MM-dd", "yyyy-MM-dd HH:mm", ResponseFormat, "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"];
    private static readonly TimeZoneInfo Turkey = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    // 2001 – 2100: bu aralıktaki tam sayı fiyat, adet ya da oran olamaz.
    private const long MinTimestamp = 978_307_200_000;
    private const long MaxTimestamp = 4_102_444_800_000;

    /// <summary>"date:" ile başlayan metinleri milisaniyeye çevirir; kök değer değişebildiği için sonuç döner.</summary>
    internal static JsonNode? ToRequest(JsonNode? node)
        => Convert(node, value => value.TryGetValue<string>(out var text) && text.StartsWith(RequestPrefix, StringComparison.OrdinalIgnoreCase)
            ? JsonValue.Create(ParseTurkeyTime(text[RequestPrefix.Length..].Trim()))
            : null);

    /// <summary>Milisaniye tarihleri Türkiye saatiyle yazar.</summary>
    internal static JsonNode? ToResponse(JsonNode? node)
        => Convert(node, value => value.TryGetValue<long>(out var number) && number is >= MinTimestamp and <= MaxTimestamp
            ? JsonValue.Create(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(number), Turkey).ToString(ResponseFormat, CultureInfo.InvariantCulture))
            : null);

    private static long ParseTurkeyTime(string text)
    {
        if (!DateTime.TryParseExact(text, RequestFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            throw AppErrors.IkasMcpInvalidDate(text);

        return new DateTimeOffset(local, Turkey.GetUtcOffset(local)).ToUnixTimeMilliseconds();
    }

    private static JsonNode? Convert(JsonNode? node, Func<JsonValue, JsonNode?> convertValue)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var (key, child) in jsonObject.ToList())
                {
                    if (Convert(child, convertValue) is { } converted && !ReferenceEquals(converted, child))
                        jsonObject[key] = converted;
                }

                return jsonObject;

            case JsonArray jsonArray:
                for (var index = 0; index < jsonArray.Count; index++)
                {
                    if (Convert(jsonArray[index], convertValue) is { } converted && !ReferenceEquals(converted, jsonArray[index]))
                        jsonArray[index] = converted;
                }

                return jsonArray;

            case JsonValue value:
                return convertValue(value) ?? value;

            default:
                return node;
        }
    }
}
