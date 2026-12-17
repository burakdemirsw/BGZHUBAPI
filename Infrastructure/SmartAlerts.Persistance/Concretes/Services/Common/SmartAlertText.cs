using System;
using System.Globalization;

namespace SmartAlerts.Persistance.Concretes.Services.Common;

/// <summary>Uyarı metinlerinin ortak biçimleri (Türkçe sayı, tarih, kısaltma).</summary>
internal static class SmartAlertText
{
    public static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    public static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var text = value.Trim();
        return text.Length <= maxLength ? text : text[..maxLength].TrimEnd();
    }

    /// <summary>Sığmayan metnin sonuna üç nokta konur.</summary>
    public static string Shorten(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..(maxLength - 1)].TrimEnd() + "…";

    public static string Count(int value) => value.ToString("N0", TurkishCulture);

    /// <summary>En çok bir ondalıklı sayı ("4,5", "12").</summary>
    public static string Decimal(double value) => value.ToString("#,##0.#", TurkishCulture);

    public static string Money(decimal value, string? currencyCode)
        => $"{value.ToString("N2", TurkishCulture)} {(currencyCode is null or "TRY" ? "TL" : currencyCode)}";

    /// <summary>Günün yazılışı ("20.12.2026").</summary>
    public static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", TurkishCulture);

    /// <summary>UTC anın Türkiye saatiyle yazılışı ("14.12 18:30").</summary>
    public static string DateTime(DateTime utc) => SmartAlertTime.UtcToTurkey(utc).ToString("dd.MM HH:mm", TurkishCulture);
}
