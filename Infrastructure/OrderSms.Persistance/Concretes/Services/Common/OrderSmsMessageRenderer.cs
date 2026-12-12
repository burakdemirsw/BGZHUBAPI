using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using OrderSms.Application.DTOs;
using P =OrderSms.Domain.Constants.OrderSmsCodes.Placeholders;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>SMS metnini dolduran değerler. Tarih UTC'dir; metne Türkiye saatiyle yazılır.</summary>
internal sealed record OrderSmsRenderValues(
    string? CustomerName,
    string OrderNumber,
    DateTime? OrderDateUtc,
    decimal? OrderAmount,
    string? CurrencyCode,
    string? CargoCompany,
    string? TrackingNumber,
    string? TrackingUrl,
    string? StatusName,
    string? BrandName);

/// <summary>SMS metnindeki yer tutucuları doldurur; panelin yer tutucu listesi ve örnek değerleri de buradadır.</summary>
internal static partial class OrderSmsMessageRenderer
{
    /// <summary>Metnin en fazla uzunluğu (dbo.OrderSmsTemplates.Template / OrderSmsMessages.Message).</summary>
    public const int MaxLength = 1000;

    /// <summary>Panelde gösterilen yer tutucular; sıra panelde düğme sırasıdır.</summary>
    public static IReadOnlyList<OrderSmsPlaceholderResponse> Placeholders { get; } =
    [
        new(P.CustomerName, "Müşterinin adı soyadı", "Ayşe Yılmaz"),
        new(P.OrderNumber, "Sipariş numarası", "SP-10245"),
        new(P.OrderDate, "Sipariş tarihi", "12.12.2026"),
        new(P.OrderAmount, "Sipariş tutarı", "1.249,90 TL"),
        new(P.CargoCompany, "Kargo firması", "Yurtiçi Kargo"),
        new(P.TrackingNumber, "Kargo takip numarası", "1234567890"),
        new(P.TrackingUrl, "Kargo takip linki", "https://kargotakip.ornek.com/1234567890"),
        new(P.StatusName, "Sitedeki sipariş durumu", "Kargoya Verildi"),
        new(P.BrandName, "Firma adı", "Mağazam"),
    ];

    /// <summary>Metin takip numarası ya da linki istiyor mu; istiyorsa SMS takip numarası gelene kadar bekletilir.</summary>
    public static bool RequiresTracking(string? template)
        => !string.IsNullOrEmpty(template)
           && (template.Contains(P.TrackingNumber, StringComparison.Ordinal) || template.Contains(P.TrackingUrl, StringComparison.Ordinal));

    /// <summary>Yer tutucuları doldurur; boş kalan değerlerden doğan çift boşluklar teke indirilir.</summary>
    public static string Render(string template, OrderSmsRenderValues values)
    {
        var text = template
            .Replace(P.CustomerName, values.CustomerName ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.OrderNumber, values.OrderNumber, StringComparison.Ordinal)
            .Replace(P.OrderDate, FormatDate(values.OrderDateUtc), StringComparison.Ordinal)
            .Replace(P.OrderAmount, FormatAmount(values.OrderAmount, values.CurrencyCode), StringComparison.Ordinal)
            .Replace(P.CargoCompany, values.CargoCompany ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.TrackingNumber, values.TrackingNumber ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.TrackingUrl, values.TrackingUrl ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.StatusName, values.StatusName ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.BrandName, values.BrandName ?? string.Empty, StringComparison.Ordinal);

        text = RepeatedSpaces().Replace(text, " ").Trim();
        return text.Length <= MaxLength ? text : text[..MaxLength];
    }

    /// <summary>
    /// Deneme SMS'i ve panel önizlemesi için örnek değerler; firma adı şirketin kendi adıdır, durum adı verilmezse
    /// "Kargoya Verildi".
    /// </summary>
    public static OrderSmsRenderValues SampleValues(string? brandName, string? statusName = null) => new(
        "Ayşe Yılmaz",
        "SP-10245",
        DateTime.UtcNow,
        1249.90m,
        "TRY",
        "Yurtiçi Kargo",
        "1234567890",
        "https://kargotakip.ornek.com/1234567890",
        statusName ?? "Kargoya Verildi",
        brandName);

    private static string FormatDate(DateTime? utc)
        => utc is { } value ? OrderSmsTime.UtcToTurkey(value).ToString("dd.MM.yyyy", OrderSmsProviderCode.TurkishCulture) : string.Empty;

    private static string FormatAmount(decimal? amount, string? currencyCode)
    {
        if (amount is null)
            return string.Empty;

        var currency = string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().ToUpperInvariant() is "TRY" or "TL"
            ? "TL"
            : currencyCode.Trim().ToUpperInvariant();
        return $"{amount.Value.ToString("N2", OrderSmsProviderCode.TurkishCulture)} {currency}";
    }

    [GeneratedRegex("[ \\t]{2,}")]
    private static partial Regex RepeatedSpaces();
}
