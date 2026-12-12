using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Ürün dizininin arama metni. Hem kayıtta hem aramada aynı dönüşüm uygulanır: küçük harf, Türkçe karakterler
/// Latin karşılığına (ç→c, ğ→g, ı→i, ö→o, ş→s, ü→u), harf / rakam dışı her şey boşluk.
/// Böylece "Gömlek", "GOMLEK" ve "gomlek" aynı ürünü bulur.
/// </summary>
internal static class StorefrontSearchText
{
    private const int MaxSearchTextLength = 1000;
    private const int MinTermLength = 2;
    private const int MaxTerms = 6;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Metni arama biçimine çevirir.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var builder = new StringBuilder(value.Length);
        var lastWasSpace = true;
        foreach (var ch in value.ToLower(Turkish))
        {
            var folded = ch switch
            {
                'ç' => 'c',
                'ğ' => 'g',
                'ı' => 'i',
                'ö' => 'o',
                'ş' => 's',
                'ü' => 'u',
                'â' => 'a',
                'î' => 'i',
                'û' => 'u',
                _ => ch,
            };

            if (char.IsLetterOrDigit(folded))
            {
                builder.Append(folded);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                // "i̇" gibi birleşik nokta işaretleri ve noktalama boşluğa döner.
                builder.Append(' ');
                lastWasSpace = true;
            }
        }

        return builder.ToString().Trim();
    }

    /// <summary>Aramanın kelimeleri (tekrarsız, en az 2 harf, en fazla 6 kelime).</summary>
    public static IReadOnlyList<string> Terms(string? query)
        => Normalize(query)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= MinTermLength)
            .Distinct()
            .Take(MaxTerms)
            .ToList();

    /// <summary>
    /// Kelimenin kökü için kaba kısaltma: Türkçe ekler ("elbiseler", "ceketi") kökle eşleşsin diye uzun kelimenin sonu
    /// kırpılır (elbiseler → elbise, pantolonlar → pantolon). Yalnız tam eşleşme bulunamazsa kullanılır.
    /// </summary>
    public static string Stem(string term)
        => term.Length <= 5 ? term : term[..Math.Max(4, term.Length - 3)];

    /// <summary>Ürünün arama metni: ad, marka, kategori, varyant adları, stok kodları ve barkodlar.</summary>
    public static string Build(StorefrontCatalogProductModel product)
    {
        var parts = new List<string?> { product.Name, product.Brand, product.Category };
        foreach (var variant in product.Variants)
        {
            parts.Add(variant.Label);
            parts.Add(variant.StockCode);
            parts.Add(variant.Barcode);
            parts.AddRange(variant.Barcodes);
        }

        var tokens = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var length = 0;
        foreach (var token in parts.SelectMany(p => Normalize(p).Split(' ', StringSplitOptions.RemoveEmptyEntries)))
        {
            if (!seen.Add(token))
                continue;
            if (length + token.Length + 1 > MaxSearchTextLength)
                break;

            tokens.Add(token);
            length += token.Length + 1;
        }

        return string.Join(' ', tokens);
    }
}
