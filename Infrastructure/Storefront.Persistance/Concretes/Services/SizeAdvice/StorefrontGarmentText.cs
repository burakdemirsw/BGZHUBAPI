using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <summary>Ürün açıklamasındaki ölçüler (çevre, cm); yazmayan ölçü boştur.</summary>
internal sealed record StorefrontGirths(double? Chest, double? Waist, double? Hip)
{
    public bool IsEmpty => Chest is null && Waist is null && Hip is null;
}

/// <summary>Mankenin ölçüleri ve giydiği beden.</summary>
internal sealed record StorefrontGarmentModel(int? HeightCm, int? WeightKg, StorefrontGirths Body, string? WornSize);

/// <summary>
/// Ürün açıklamasından okunan bilgiler. <see cref="IsStretch"/> ve <see cref="IsLoose"/> açıklamada geçmiyorsa boştur.
/// <see cref="SizeShift"/>: "bir beden büyük / küçük tercih edin" notu (+1 / -1).
/// </summary>
internal sealed record StorefrontGarmentInfo(
    StorefrontGirths Girths,
    string? MeasuredSize,
    bool? IsStretch,
    bool? IsLoose,
    int SizeShift,
    StorefrontGarmentModel? Model);

/// <summary>
/// Mağazanın ürün açıklamasını okur: "Göğüs Çevresi: 96 cm", "Esnek değildir", "Ölçümler S bedene göre yapılmıştır",
/// "Model Bilgisi: 1.70 cm 55 kg … Çekimde M beden kullanılmıştır". Mankenin ölçüleri ürününkiyle karışmasın diye metin ikiye ayrılır.
/// </summary>
internal static partial class StorefrontGarmentText
{
    private const string SizePattern = @"(x{0,3}s|m|x{0,3}l|[2-5]\s?xl|std|standart|\d{2})";
    private const double MinWidth = 25;
    /// <summary>Bundan küçük "çevre" aslında ürünün düz serilmiş genişliğidir ("Basen Çevresi: 48 cm"); iki katı alınır.</summary>
    private const double MinGirth = 50;
    private const double MaxGirth = 220;
    /// <summary>"En" ve "eni" bundan küçükse ürünün düz serilmiş genişliğidir; çevre iki katıdır.</summary>
    private const double MaxFlatWidth = 65;
    /// <summary>Manken bölümünün sonu yazmıyorsa bölüm bu kadar karakter sayılır.</summary>
    private const int ModelSectionLength = 220;

    /// <param name="text">Ürün açıklamasının düz metni (StorefrontHtmlText).</param>
    public static StorefrontGarmentInfo Parse(string? text)
    {
        var value = Fold(text);
        var (garment, modelText) = SplitModel(value);

        return new StorefrontGarmentInfo(
            new StorefrontGirths(
                Girth(ChestRegex(), garment) ?? FlatWidth(garment),
                Girth(WaistRegex(), garment),
                Girth(HipRegex(), garment)),
            Group(MeasuredSizeRegex().Match(value)),
            NotStretchRegex().IsMatch(garment) ? false : garment.Contains("esnek") || garment.Contains("strec") ? true : null,
            LooseRegex().IsMatch(garment) ? true : TightRegex().IsMatch(garment) ? false : null,
            SizeUpRegex().IsMatch(garment) ? 1 : SizeDownRegex().IsMatch(garment) ? -1 : 0,
            ReadModel(modelText, value));
    }

    private static (string Garment, string? Model) SplitModel(string text)
    {
        var start = ModelStartRegex().Match(text);
        if (!start.Success)
            return (text, null);

        var rest = text[start.Index..];
        var end = WornSizeRegex().Match(rest);
        var length = end.Success ? end.Index + end.Length : int.Min(rest.Length, ModelSectionLength);
        return (text[..start.Index] + "\n" + rest[length..], rest[..length]);
    }

    private static StorefrontGarmentModel? ReadModel(string? modelText, string fullText)
    {
        if (modelText is null)
            return null;

        var height = ModelHeightRegex().Match(modelText);
        var weight = WeightRegex().Match(modelText);
        var model = new StorefrontGarmentModel(
            height.Success ? (int.Parse(height.Groups[1].Value, CultureInfo.InvariantCulture) * 100) + int.Parse(height.Groups[2].Value, CultureInfo.InvariantCulture) : null,
            weight.Success ? int.Parse(weight.Groups[1].Value, CultureInfo.InvariantCulture) : null,
            new StorefrontGirths(Girth(ChestRegex(), modelText), Girth(WaistRegex(), modelText), Girth(HipRegex(), modelText)),
            Group(WornSizeRegex().Match(fullText)));
        return model is { HeightCm: null, WeightKg: null, WornSize: null } && model.Body.IsEmpty ? null : model;
    }

    /// <summary>İlk geçerli ölçü. "Göğüs eni" küçükse düz genişliktir; büyükse çevre olduğu hâlde "eni" yazılmıştır.</summary>
    private static double? Girth(Regex regex, string text)
        => regex.Matches(text)
            .Select(m =>
            {
                var number = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                var isWidth = number < MinGirth || (number < MaxFlatWidth && m.Groups[1].Value.StartsWith("en", System.StringComparison.Ordinal));
                return number < MinWidth ? 0 : isWidth ? number * 2 : number;
            })
            .Where(number => number is >= MinGirth and <= MaxGirth)
            .Select(number => (double?)number)
            .FirstOrDefault();

    /// <summary>Göğüs ölçüsü yazmayan üstte "En: 45 cm" (düz genişlik).</summary>
    private static double? FlatWidth(string text)
    {
        var match = WidthRegex().Match(text);
        return match.Success && double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) is var width and > MinWidth and < MaxFlatWidth
            ? width * 2
            : null;
    }

    private static string? Group(Match match) => match.Success ? match.Groups[1].Value : null;

    /// <summary>Küçük harf, Türkçe karakterler Latin karşılığına; noktalama ve satırlar kalır.</summary>
    private static string Fold(string? text)
        => string.Concat((text ?? string.Empty).ToLower(CultureInfo.GetCultureInfo("tr-TR")).Select(ch => ch switch
        {
            'ç' => "c", 'ğ' => "g", 'ı' => "i", 'ö' => "o", 'ş' => "s", 'ü' => "u", '̇' => "", _ => ch.ToString(),
        }));

    [GeneratedRegex(@"gogus\s*(cevres\w*|eni?\b|genislig\w*)?\s*:?\s*(\d{2,3})")]
    private static partial Regex ChestRegex();

    [GeneratedRegex(@"\bbel\s*(cevres\w*|eni?\b|genislig\w*)?\s*:?\s*(\d{2,3})")]
    private static partial Regex WaistRegex();

    [GeneratedRegex(@"\b(?:basen|kalca)\s*(cevres\w*|eni?\b|genislig\w*)?\s*:?\s*(\d{2,3})")]
    private static partial Regex HipRegex();

    [GeneratedRegex(@"\ben\s*:\s*(\d{2,3})\s*cm")]
    private static partial Regex WidthRegex();

    [GeneratedRegex(@"esnek\w*\s*(?:bir\s*)?(?:kumas\w*\s*)?degil")]
    private static partial Regex NotStretchRegex();

    [GeneratedRegex(@"oversize|salas|(?:bol|genis|rahat)\s*kalip")]
    private static partial Regex LooseRegex();

    [GeneratedRegex(@"(?:dar|slim)\s*(?:kalip|fit)")]
    private static partial Regex TightRegex();

    [GeneratedRegex(@"(?:bir|1)\s*beden\s*buyuk\s*(?:tercih|al|secin|secme|oner)")]
    private static partial Regex SizeUpRegex();

    [GeneratedRegex(@"(?:bir|1)\s*beden\s*kucuk\s*(?:tercih|al|secin|secme|oner)")]
    private static partial Regex SizeDownRegex();

    [GeneratedRegex(@"\b(?:model|manken)\w*\s*(?:bilgi|olcu|uzerinde|\d|boy|:)")]
    private static partial Regex ModelStartRegex();

    [GeneratedRegex(@"([12])\s*[.,]?\s*(\d{2})\s*(?:cm|m\b|boy)")]
    private static partial Regex ModelHeightRegex();

    [GeneratedRegex(@"(\d{2,3})\s*(?:kg|kilo)")]
    private static partial Regex WeightRegex();

    [GeneratedRegex(@"(?:cekimde|uzerinde\w*(?:\s+urun)?|giydigi(?:\s+beden)?\s*:?|manken(?:imiz)?|model(?:imiz)?)\s+" + SizePattern + @"\s+(?:be)?den")]
    private static partial Regex WornSizeRegex();

    [GeneratedRegex(@"olcu\w*\s+" + SizePattern + @"\s+(?:be)?den")]
    private static partial Regex MeasuredSizeRegex();
}
