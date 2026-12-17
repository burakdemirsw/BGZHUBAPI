using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CartReminder.Application.DTOs;
using CartReminder.Domain.Constants;
using P = CartReminder.Domain.Constants.CartReminderCodes.Placeholders;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>SMS'teki hediye çekinin bilgileri.</summary>
internal sealed record CartReminderVoucherValues(
    string Code,
    string DiscountType,
    decimal DiscountValue,
    decimal MinimumAmount,
    DateOnly EndDate);

/// <summary>SMS metnini dolduran değerler. Tarih UTC'dir; metne Türkiye saatiyle yazılır.</summary>
/// <param name="OrderNumber">Müşterinin bildiği sipariş numarası; sitede yoksa (ikas, Shopify) null.</param>
internal sealed record CartReminderRenderValues(
    string? CustomerName,
    string? OrderNumber,
    DateTime OrderDateUtc,
    decimal? OrderAmount,
    string? CurrencyCode,
    string? BrandName,
    string? PaymentUrl,
    string? StoreUrl,
    CartReminderVoucherValues? Voucher);

/// <summary>SMS metnindeki yer tutucuları doldurur; panelin yer tutucu listesi ve örnek değerleri de buradadır.</summary>
internal static partial class CartReminderMessageRenderer
{
    /// <summary>Metnin en fazla uzunluğu (CartReminderSettings metin kolonları ve CartReminderMessages.Message).</summary>
    public const int MaxLength = 1000;

    /// <summary>Örnek SMS'teki çek kodunun rastgele bölümü.</summary>
    private const string SampleCodeSuffix = "7K2M9QXA";

    /// <summary>Panelde gösterilen yer tutucular; sıra panelde düğme sırasıdır.</summary>
    public static IReadOnlyList<CartReminderPlaceholderResponse> Placeholders { get; } =
    [
        new(P.CustomerName, "Müşterinin adı soyadı", "Ayşe Yılmaz", false),
        new(P.OrderNumber, "Sipariş numarası", "SP-10245", false),
        new(P.OrderDate, "Sipariş tarihi", "17.12.2026", false),
        new(P.OrderAmount, "Sipariş tutarı", "1.249,90 TL", false),
        new(P.BrandName, "Firma adı", "Mağazam", false),
        new(P.PaymentUrl, "Ödeme bağlantısı (site vermezse mağaza bağlantısı)", "https://www.ornek.com/odeme/10245", false),
        new(P.StoreUrl, "Mağaza bağlantısı", "https://www.ornek.com", false),
        new(P.VoucherCode, "Hediye çekinin kodu", "SEPET" + SampleCodeSuffix, true),
        new(P.VoucherValue, "İndirim (tutar ya da oran)", "%10", true),
        new(P.VoucherEndDate, "Çekin son günü", "24.12.2026", true),
        new(P.VoucherMinimumAmount, "Çek için en az alışveriş tutarı", "500 TL", true),
    ];

    private static readonly string[] VoucherKeys = Placeholders.Where(p => p.IsVoucherOnly).Select(p => p.Key).ToArray();

    /// <summary>Metin hediye çekinin bilgilerini kullanıyor mu; çeksiz metinde kullanılamaz.</summary>
    public static bool UsesVoucher(string template)
        => VoucherKeys.Any(key => template.Contains(key, StringComparison.Ordinal));

    /// <summary>
    /// Yer tutucuları doldurur; boş kalan değerlerden doğan çift boşluklar teke indirilir. Sipariş numarası yoksa "{OrderNumber}
    /// numaralı" sözü de çıkarılır: "… mağazasındaki siparişinizin ödemesi tamamlanmadı" olur.
    /// </summary>
    public static string Render(string template, CartReminderRenderValues values)
    {
        var voucher = values.Voucher;
        var orderDate = DateOnly.FromDateTime(CartReminderTime.UtcToTurkey(values.OrderDateUtc));
        var text = (values.OrderNumber is null ? NumberPhrase().Replace(template, string.Empty) : template)
            .Replace(P.CustomerName, values.CustomerName ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.OrderNumber, values.OrderNumber ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.OrderDate, FormatDate(orderDate), StringComparison.Ordinal)
            .Replace(P.OrderAmount, values.OrderAmount is { } amount ? FormatMoney(amount, "N2", values.CurrencyCode) : string.Empty, StringComparison.Ordinal)
            .Replace(P.BrandName, values.BrandName ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.PaymentUrl, values.PaymentUrl ?? values.StoreUrl ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.StoreUrl, values.StoreUrl ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.VoucherCode, voucher?.Code ?? string.Empty, StringComparison.Ordinal)
            .Replace(P.VoucherValue, voucher is null ? string.Empty : FormatDiscount(voucher.DiscountType, voucher.DiscountValue), StringComparison.Ordinal)
            .Replace(P.VoucherMinimumAmount, voucher is null ? string.Empty : FormatMoney(voucher.MinimumAmount, "#,##0.##", null), StringComparison.Ordinal)
            .Replace(P.VoucherEndDate, voucher is null ? string.Empty : FormatDate(voucher.EndDate), StringComparison.Ordinal);

        text = RepeatedSpaces().Replace(text, " ").Trim();
        return text.Length <= MaxLength ? text : text[..MaxLength];
    }

    /// <summary>Deneme SMS'i için örnek değerler; firma adı ve çek ayarları şirketin kendisinindir.</summary>
    public static CartReminderRenderValues SampleValues(string? brandName, string? storeUrl, CartReminderVoucherSettingResponse? voucher) => new(
        "Ayşe Yılmaz",
        "SP-10245",
        DateTime.UtcNow,
        1249.90m,
        "TRY",
        brandName,
        null,
        storeUrl,
        voucher is null
            ? null
            : new CartReminderVoucherValues(
                voucher.CodePrefix + SampleCodeSuffix,
                voucher.DiscountType,
                voucher.DiscountValue,
                voucher.MinimumAmount,
                VoucherEndDate(voucher.ValidDays)));

    /// <summary>Bugün açılan çekin son günü: <paramref name="validDays"/> gün sonrası (7 gün → 17'sinde açılan 24'ünde biter).</summary>
    public static DateOnly VoucherEndDate(int validDays) => CartReminderTime.Today().AddDays(validDays);

    /// <summary>"%10" ya da "100 TL".</summary>
    private static string FormatDiscount(string discountType, decimal value)
        => discountType == CartReminderCodes.DiscountTypes.Percent
            ? "%" + value.ToString("0.##", CartReminderText.TurkishCulture)
            : FormatMoney(value, "#,##0.##", null);

    private static string FormatDate(DateOnly date) => date.ToString("dd.MM.yyyy", CartReminderText.TurkishCulture);

    private static string FormatMoney(decimal amount, string format, string? currencyCode)
    {
        var code = currencyCode?.Trim().ToUpperInvariant();
        var currency = string.IsNullOrEmpty(code) || code is "TRY" or "TL" ? "TL" : code;
        return $"{amount.ToString(format, CartReminderText.TurkishCulture)} {currency}";
    }

    [GeneratedRegex("[ \\t]{2,}")]
    private static partial Regex RepeatedSpaces();

    /// <summary>"{OrderNumber} numaralı ", "{OrderNumber} nolu ", "{OrderNumber} no'lu ".</summary>
    [GeneratedRegex("\\{OrderNumber\\}\\s*(numaral[ıi]|no['’]?lu)\\s*", RegexOptions.IgnoreCase)]
    private static partial Regex NumberPhrase();
}
