#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Application.Helpers.SizeAdvice;

/// <summary>Vücut ölçüleri (çevre, cm).</summary>
public readonly record struct BodySize(double Chest, double Waist, double Hip);

/// <summary>
/// Ürünün bir bedeni. <see cref="Rank"/> bedenin sırasıdır (S = 1, M = 2, L = 3); ürün ölçüsü bedenden bedene bununla taşınır.
/// Tek bedende <see cref="Body"/> yoktur.
/// </summary>
public sealed record GarmentSize(string Label, double Rank, BodySize? Body)
{
    public bool IsOneSize => Body is null;
}

/// <summary>
/// Beden adlarını okur ve her bedenin karşılık geldiği vücut ölçüsünü verir. Kadın: XS = 34, S = 36, M = 38…; erkek: harf ya da
/// göğüs çevresinin yarısı (48, 50…). Ayakkabı numarası ve inç bedenler (28, 29, 31) tanınmaz: boy ve kilodan önerilemez.
/// </summary>
public static partial class SizeScale
{
    private const string OneSizeLabel = "STD";
    private static readonly string[] Letters = ["XS", "S", "M", "L", "XL", "2XL", "3XL", "4XL", "5XL"];

    /// <summary>Kadın bedenleri, XS'ten (34) başlar.</summary>
    private static readonly BodySize[] Female =
    [
        new(80, 62, 88), new(84, 66, 92), new(88, 70, 96), new(92, 74, 100), new(96, 78, 104),
        new(100, 82, 108), new(104, 86, 112), new(110, 92, 117), new(116, 98, 122),
    ];

    /// <summary>Erkek harf bedenleri, XS'ten başlar.</summary>
    private static readonly BodySize[] Male =
    [
        new(88, 76, 90), new(94, 82, 95), new(100, 88, 100), new(106, 94, 105), new(112, 100, 110),
        new(118, 106, 115), new(124, 112, 120), new(130, 118, 125), new(136, 124, 130),
    ];

    /// <summary>Beden adı; tanınmıyorsa null. "S/M", "36-38" gibi aralıkta iki bedenin ortası alınır.</summary>
    public static GarmentSize? Parse(string? value, bool isMale)
    {
        var text = Clean(value);
        if (text.Length == 0)
            return null;
        if (ParseSingle(text, text, isMale) is { } single)
            return single;

        var range = RangeRegex().Match(text);
        if (!range.Success
            || ParseSingle(range.Groups[1].Value, text, isMale) is not { Body: { } low } first
            || ParseSingle(range.Groups[2].Value, text, isMale) is not { Body: { } high } second)
            return null;

        return new GarmentSize(text, (first.Rank + second.Rank) / 2,
            new BodySize((low.Chest + high.Chest) / 2, (low.Waist + high.Waist) / 2, (low.Hip + high.Hip) / 2));
    }

    /// <summary>Varyant adındaki ("Siyah / M") beden; yoksa null.</summary>
    public static GarmentSize? FromLabel(string variantLabel, bool isMale)
        => variantLabel
            .Split(" / ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Reverse()
            .Select(part => Parse(part, isMale))
            .FirstOrDefault(size => size is not null);

    /// <summary>
    /// Ürünün satıştaki bedenleri, küçükten büyüğe. Tanınmayan sayı varsa (28, 37 gibi) bütün bedenler inç ya da ayakkabı
    /// numarası olabileceği için liste boş döner.
    /// </summary>
    public static IReadOnlyList<GarmentSize> Of(IEnumerable<string> variantLabels, bool isMale)
    {
        var sizes = new Dictionary<string, GarmentSize>(StringComparer.Ordinal);
        foreach (var label in variantLabels)
        {
            if (FromLabel(label, isMale) is { } size)
                sizes.TryAdd(size.Label, size);
            else if (label.Split(" / ").Any(part => NumberRegex().IsMatch(part.Trim())))
                return [];
        }

        return sizes.Values.OrderBy(s => s.Rank).ToList();
    }

    private static string Clean(string? value)
    {
        var text = (value ?? string.Empty).Trim().ToUpperInvariant().Replace("BEDEN", string.Empty, StringComparison.Ordinal).Trim();
        return text is "STD" or "STANDART" or "STANDARD" or "TEK" or "ONE SIZE" or "ONESIZE" ? OneSizeLabel : text;
    }

    private static GarmentSize? ParseSingle(string text, string label, bool isMale)
    {
        if (text == OneSizeLabel)
            return new GarmentSize(OneSizeLabel, 0, null);

        var letter = text.Replace(" ", string.Empty, StringComparison.Ordinal) switch
        {
            "XXL" => "2XL",
            "XXXL" => "3XL",
            var other => other,
        };
        var index = Array.IndexOf(Letters, letter);
        if (index >= 0)
            return new GarmentSize(label, index, (isMale ? Male : Female)[index]);

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number % 2 != 0)
            return null;
        if (isMale)
            return number is >= 44 and <= 62
                ? new GarmentSize(label, (number - 44) / 2d, new BodySize(number * 2, (number * 2) - 12, number * 2))
                : null;

        index = (number - 34) / 2;
        return number >= 34 && index < Female.Length ? new GarmentSize(label, index, Female[index]) : null;
    }

    [GeneratedRegex(@"^([A-Z0-9]+)\s*[/\-]\s*([A-Z0-9]+)$")]
    private static partial Regex RangeRegex();

    [GeneratedRegex(@"^\d{2,3}$")]
    private static partial Regex NumberRegex();
}
