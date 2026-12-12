using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>Sağlayıcı alanını Excel hücresinin tipine çevirir; okunamayan değer null döner.</summary>
internal static class ExportValueReader
{
    // Türkiye'de yaz saati uygulaması yok; fark sabittir.
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    internal const string TrueText = "Evet";
    internal const string FalseText = "Hayır";

    private const long MinEpochMilliseconds = 100_000_000_000;

    // Excel 1900 öncesini tutmaz; sağlayıcılar boş tarihi 0001 ya da 1900 yılıyla gönderir.
    private const int MinYear = 1901;

    private static readonly string[] LocalDateFormats =
    [
        "dd/MM/yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss",
        "dd.MM.yyyy", "dd.MM.yyyy HH:mm", "dd.MM.yyyy HH:mm:ss",
        "dd-MM-yyyy", "dd-MM-yyyy HH:mm", "dd-MM-yyyy HH:mm:ss"
    ];

    internal static string? ReadText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => NullIfBlank(value.GetString()),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => TrueText,
        JsonValueKind.False => FalseText,
        JsonValueKind.Array => NullIfBlank(string.Join(", ", value.EnumerateArray().Select(ReadItemText).Where(text => text is not null))),
        _ => null
    };

    internal static decimal? ReadNumber(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
            return value.TryGetDecimal(out var number) ? number : null;

        return value.ValueKind == JsonValueKind.String
            && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;
    }

    /// <param name="isLocalEpoch">
    /// Sayısal değer UTC değil, Türkiye saatinin milisaniye karşılığıdır (Trendyol sipariş tarihi); saat farkı eklenmez.
    /// </param>
    internal static DateTime? ReadDate(JsonElement value, bool isLocalEpoch = false)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            if (!value.TryGetInt64(out var milliseconds) || milliseconds < MinEpochMilliseconds)
                return null;

            var date = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
            return isLocalEpoch ? date : date + TurkeyOffset;
        }

        return value.ValueKind == JsonValueKind.String ? ParseDate(value.GetString()) : null;
    }

    /// <summary>Saat dilimi taşıyan metin Türkiye saatine çevrilir; taşımayan metin zaten Türkiye saatidir.</summary>
    internal static DateTime? ParseDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        if (DateTime.TryParseExact(text.Trim(), LocalDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return NullIfEmptyDate(local);

        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed))
            return null;

        return NullIfEmptyDate(parsed.Kind == DateTimeKind.Unspecified ? parsed : parsed.ToUniversalTime() + TurkeyOffset);
    }

    private static DateTime? NullIfEmptyDate(DateTime value) => value.Year < MinYear ? null : value;

    /// <summary>Özellik listeleri ({ name, value }) "Renk: Siyah" biçiminde yazılır.</summary>
    private static string? ReadItemText(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return item.ValueKind == JsonValueKind.Array ? null : ReadText(item);

        var name = ExportJsonPath.Find(item, "name") is { } nameElement ? ReadText(nameElement) : null;
        var value = ExportJsonPath.Find(item, "value") is { } valueElement ? ReadText(valueElement) : null;

        return value is null ? name : name is null ? value : $"{name}: {value}";
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
