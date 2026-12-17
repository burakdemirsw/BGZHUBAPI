using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;
/// <summary>
/// Nebim Integrator'ın WCF (DataContractJsonSerializer) çıktısındaki tarih ve saat alanlarını okunur metne çevirir.
/// Ham hali (<c>"\/Date(ms)\/"</c>, Ticks/TotalDays içeren TimeSpan nesnesi) modele verildiğinde model tarihi uyduruyor,
/// tabloda da hücreler JSON nesnesi olarak görünüyordu.
/// </summary>
internal static partial class NebimResponseNormalizer
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";

    // Nebim sunucuları Türkiye saatiyle çalışır; offset'siz WCF tarihi UTC ms'dir ve yerel güne bu dilimle çevrilir.
    private static readonly TimeZoneInfo NebimTimeZone = ResolveNebimTimeZone();

    [GeneratedRegex(@"^/Date\((-?\d+)([+-]\d{4})?\)/$")]
    private static partial Regex WcfDateRegex();

    /// <summary>
    /// JSON içindeki WCF tarih ve TimeSpan değerlerini dönüştürür; JSON çözümlenemezse girdiyi aynen döner.
    /// </summary>
    internal static string Normalize(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson) || !(responseJson.Contains("Date(") || responseJson.Contains("\"Ticks\"")))
            return responseJson;

        try
        {
            using var document = JsonDocument.Parse(responseJson);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                WriteNormalized(writer, document.RootElement);

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return responseJson;
        }
    }

    private static void WriteNormalized(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object when TryFormatTimeSpan(element, out var time):
                writer.WriteStringValue(time);
                break;

            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    WriteNormalized(writer, property.Value);
                }
                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteNormalized(writer, item);
                writer.WriteEndArray();
                break;

            case JsonValueKind.String when TryFormatWcfDate(element.GetString(), out var date):
                writer.WriteStringValue(date);
                break;

            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static bool TryFormatWcfDate(string? value, out string formatted)
    {
        formatted = string.Empty;
        if (value is null)
            return false;

        var match = WcfDateRegex().Match(value);
        if (!match.Success || !long.TryParse(match.Groups[1].Value, out var milliseconds))
            return false;

        var utc = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        var local = match.Groups[2].Success
            ? utc.ToOffset(ParseOffset(match.Groups[2].Value))
            : TimeZoneInfo.ConvertTime(utc, NebimTimeZone);

        formatted = FormatDate(local.DateTime);
        return true;
    }

    /// <summary>Saati olmayan tarih yalnız gün olarak yazılır.</summary>
    internal static string FormatDate(DateTime date)
        => date.ToString(date.TimeOfDay == TimeSpan.Zero ? DateFormat : DateTimeFormat, CultureInfo.InvariantCulture);

    internal static string FormatTime(TimeSpan time)
        => time.ToString(time.Days > 0 ? @"d\.hh\:mm\:ss" : @"hh\:mm\:ss", CultureInfo.InvariantCulture);

    private static TimeSpan ParseOffset(string offset)
    {
        var sign = offset[0] == '-' ? -1 : 1;
        var hours = int.Parse(offset.AsSpan(1, 2), CultureInfo.InvariantCulture);
        var minutes = int.Parse(offset.AsSpan(3, 2), CultureInfo.InvariantCulture);
        return new TimeSpan(sign * hours, sign * minutes, 0);
    }

    // WCF TimeSpan'i Ticks + TotalXxx alanlarıyla nesne olarak serileştirir; Ticks ve TotalSeconds birlikteyse TimeSpan kabul edilir.
    private static bool TryFormatTimeSpan(JsonElement element, out string formatted)
    {
        formatted = string.Empty;
        if (!element.TryGetProperty("Ticks", out var ticksElement)
            || !element.TryGetProperty("TotalSeconds", out _)
            || !ticksElement.TryGetInt64(out var ticks))
            return false;

        formatted = FormatTime(TimeSpan.FromTicks(ticks));
        return true;
    }

    private static TimeZoneInfo ResolveNebimTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.Local;
        }
    }
}
