using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Ai.Application.DTOs.Report;

/// <summary>
/// AI Sohbet kısayolunun adı: kayıtlı rapor sohbete "/ad" yazılınca AI çalışmadan çalışır. Ad küçük harf, rakam, "-" ve "_"
/// taşır; Türkçe harfler karşılığına çevrilir (çğıöşü → cgiosu), böylece "/TrendyolKontrol" ile "/trendyolkontrol" aynıdır.
/// </summary>
public static partial class AiReportCommands
{
    public const int MinLength = 2;
    public const int MaxLength = 50;

    /// <summary>Sohbetin kendi komutu (<c>/reply</c>); kısayol adı olamaz.</summary>
    private static readonly string[] Reserved = ["reply"];

    /// <summary>Adın kurala uyan hâli; uymuyorsa null. Baştaki "/" atılır.</summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var builder = new StringBuilder();
        foreach (var character in value.Trim().TrimStart('/'))
        {
            builder.Append(character switch
            {
                'ç' or 'Ç' => 'c',
                'ğ' or 'Ğ' => 'g',
                'ı' or 'I' or 'İ' or 'i' => 'i',
                'ö' or 'Ö' => 'o',
                'ş' or 'Ş' => 's',
                'ü' or 'Ü' => 'u',
                _ => char.ToLowerInvariant(character)
            });
        }

        var command = builder.ToString();
        return CommandRegex().IsMatch(command) && Array.IndexOf(Reserved, command) < 0 ? command : null;
    }

    /// <summary>Mesaj yalnız bir kısayoldan oluşuyor (ör. "/trendyolticimaxkontrol"); adın kurala uyan hâli döner.</summary>
    public static bool TryParseMessage(string? message, out string command)
    {
        command = string.Empty;
        var text = message?.Trim();
        if (text is null || text.Length < 2 || text[0] != '/' || text.AsSpan(1).ContainsAny(" \t\r\n/"))
            return false;

        if (Normalize(text) is not { } normalized)
            return false;

        command = normalized;
        return true;
    }

    /// <summary>Kurala uymayan ad için kullanıcıya gösterilecek açıklama.</summary>
    public static string Rule => $"Kısayol adı {MinLength}-{MaxLength} karakter olur; harf, rakam, - ve _ taşır, boşluk taşımaz (ör. trendyolticimaxkontrol). \"/reply\" kullanılamaz.";

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]{1,49}$")]
    private static partial Regex CommandRegex();
}
