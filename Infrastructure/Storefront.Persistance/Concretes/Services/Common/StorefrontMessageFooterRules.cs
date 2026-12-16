using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Mesaj sonu metni (<see cref="StorefrontWidget.MessageFooter"/>): asistanın her cevabının sonuna olduğu gibi eklenen kelime,
/// cümle ya da emoji; temsilcinin mesajına yalnız <see cref="StorefrontWidget.AddFooterToOperatorMessages"/> açıksa eklenir.
/// Metin mesaja kaydedilirken eklenir: ziyaretçi, Sohbetler ve bildirim aynı metni görür. AI'a yazdırılmaz; geçmişte de
/// silinerek verilir, AI kendisi yazmaya başlamaz.
/// </summary>
internal static partial class StorefrontMessageFooterRules
{
    public const int MaxLength = 200;

    /// <summary>Mesajın kaydedildiği kolonun sınırı (StorefrontChatMessages.Content); metin eklenince aşılacaksa eklenmez.</summary>
    private const int MaxMessageLength = 4000;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Panelden gelen metni saklanacak biçime getirir: baştaki / sondaki boşluk silinir, satır sonu ve art arda boşluk tek
    /// boşluk olur. Boşsa null; uzunsa STOREFRONT_207.
    /// </summary>
    public static string? Normalize(string? footer)
    {
        if (string.IsNullOrWhiteSpace(footer))
            return null;
        var text = WhitespaceRegex().Replace(footer.Trim(), " ");
        return text.Length > MaxLength ? throw StorefrontErrors.MessageFooterTooLong(MaxLength) : text;
    }

    /// <summary>Temsilcinin mesajına eklenecek metin; ayar kapalıysa null.</summary>
    public static string? ForOperator(StorefrontWidget widget)
        => widget.AddFooterToOperatorMessages ? widget.MessageFooter : null;

    /// <summary>
    /// Metni mesajın sonuna ekler: tek satırlık mesajda bir boşlukla aynı satıra, çok satırlı mesajda (liste, paragraf) alt
    /// satıra. Yazısız mesaja (yalnız kart) eklenmez; mesaj zaten metinle bitiyorsa (Türkçe büyük / küçük harf kuralıyla)
    /// ikinci kez eklenmez.
    /// </summary>
    public static string Append(string text, string? footer)
    {
        var body = text.TrimEnd();
        if (string.IsNullOrEmpty(footer) || body.Length == 0 || body.EndsWith(footer, ignoreCase: true, Turkish))
            return text;
        var result = body + (body.Contains('\n') ? "\n\n" : " ") + footer;
        return result.Length > MaxMessageLength ? text : result;
    }

    /// <summary>AI'a verilen geçmişte mesajın sonundaki metni siler; AI cevaplarının ortak sonunu kendisi yazmaya başlamaz.</summary>
    public static string Strip(string text, string? footer)
    {
        if (string.IsNullOrEmpty(footer))
            return text;
        var body = text.TrimEnd();
        return body.Length > footer.Length && body.EndsWith(footer, ignoreCase: true, Turkish)
            ? body[..^footer.Length].TrimEnd()
            : text;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
