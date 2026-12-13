using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Application.Helpers.SizeAdvice;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>Müşterinin soruda yazdığı ölçüler; yazmadığı boştur.</summary>
public sealed record MarketplaceQuestionBody(double? HeightCm, double? WeightKg, BodyGirths Measured, string? Preference)
{
    public static readonly MarketplaceQuestionBody Empty = new(null, null, new BodyGirths(null, null, null), null);

    /// <summary>Bu soruda yazmayan bilgiyi müşterinin önceki sorusundan tamamlar ("L olur mu" gibi devam soruları).</summary>
    public MarketplaceQuestionBody FillFrom(MarketplaceQuestionBody previous) => new(
        HeightCm ?? previous.HeightCm,
        WeightKg ?? previous.WeightKg,
        new BodyGirths(Measured.Chest ?? previous.Measured.Chest, Measured.Waist ?? previous.Measured.Waist, Measured.Hip ?? previous.Measured.Hip),
        Preference ?? previous.Preference);
}

/// <summary>
/// Pazaryeri sorusundan boy, kilo ve vücut ölçüsü okur: "165 boy 60 kilo", "boy 1:58 kilo 58", "158/72 kilo", "boy 65 kilo 72".
/// Emin olunamayan metinde (iki kişinin ölçüsü, tek başına sayı, hamilelik) bilgi boş kalır; yanlış ölçüyle beden
/// önermektense önerilmez. Okunan bilgi metinden çıkarılarak ilerlenir: ürünün bedeni, çevre ölçüleri, boy, en son kilo.
/// Böylece "boy 1.58 kilo 58" içindeki boy kilo sanılmaz.
/// </summary>
public static partial class MarketplaceQuestionBodyText
{
    private const double MinHeightCm = 140, MaxHeightCm = 210;
    private const double MinWeightKg = 35, MaxWeightKg = 160;
    private const double MinGirthCm = 55, MaxGirthCm = 170;
    /// <summary>"166 ya da 167", "55-56 kilo": iki değer en çok bu kadar ayrıysa ortası alınır.</summary>
    private const double MaxHeightRangeCm = 3, MaxWeightRangeKg = 6;
    /// <summary>İkili bedende ("38-40 beden") iki beden arasındaki en büyük fark.</summary>
    private const int MaxSizeRange = 4;
    /// <summary>Boyun metinden çıkarıldığı yer.</summary>
    private const string HeightMark = " # ";

    public static MarketplaceQuestionBody Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return MarketplaceQuestionBody.Empty;

        var value = GarmentText.Fold(text).Replace('\n', ' ');
        // Hamilelikte boy ve kilodan beden çıkmaz; soru temsilciye kalır.
        if (PregnancyRegex().IsMatch(value))
            return MarketplaceQuestionBody.Empty;

        var preference = ReadPreference(value);
        value = MaskSizes(value);
        var girths = ReadGirths(ref value);
        var height = ReadHeight(ref value);
        return new MarketplaceQuestionBody(height, ReadWeight(value, height.HasValue), girths, preference);
    }

    /// <summary>"38 beden", "42 razmer" ve "85B" müşterinin ölçüsü değildir. "58 38 beden" içindeki 58 kilodur, kalır.</summary>
    private static string MaskSizes(string text)
        => SizeNumberRegex().Replace(BraSizeRegex().Replace(text, " "), match =>
        {
            if (!match.Groups["first"].Success)
                return " beden ";
            var first = int.Parse(match.Groups["first"].Value, CultureInfo.InvariantCulture);
            var second = int.Parse(match.Groups["size"].Value, CultureInfo.InvariantCulture);
            return Math.Abs(second - first) <= MaxSizeRange ? " beden " : $"{first} beden ";
        });

    private static BodyGirths ReadGirths(ref string text)
    {
        // "göğüs 93 bel 85" ile "109 cm göğüs 71 cm bel" ayrı düzendir; hangisi çok eşleşiyorsa cümle öyle yazılmıştır.
        var wordFirst = GirthAfterWordRegex().Matches(text);
        var numberFirst = GirthBeforeWordRegex().Matches(text);
        // "85 kalça 106": sayı iki yanda da var, hangisi olduğu belli değil.
        if (wordFirst.Count == 1 && numberFirst.Count == 1 && wordFirst[0].Groups["word"].Index == numberFirst[0].Groups["word"].Index)
            return new BodyGirths(null, null, null);

        var matches = (numberFirst.Count > wordFirst.Count ? numberFirst : wordFirst)
            .Select(m => (Word: m.Groups["word"].Value, Cm: Number(m.Groups["cm"]), m.Value))
            .Where(m => m.Cm is >= MinGirthCm and <= MaxGirthCm)
            .ToList();
        foreach (var match in matches)
            text = text.Replace(match.Value, " ");

        double? Of(params string[] words) => Single(matches.Where(m => words.Any(w => m.Word.StartsWith(w, StringComparison.Ordinal))).Select(m => m.Cm).ToList(), 0);
        return new BodyGirths(Of("gogus", "gogs"), Of("bel"), Of("basen", "kalca"));
    }

    private static double? ReadHeight(ref string text)
    {
        var heights = new List<double>();
        string Take(string value, Regex regex, Func<Match, double> read) => regex.Replace(value, match =>
        {
            var height = read(match);
            if (height is < MinHeightCm or > MaxHeightCm)
                return match.Value;
            heights.Add(height);
            return HeightMark;
        });

        text = Take(SpokenOneRegex().Replace(text, "1 "), HeightRegex(), match =>
        {
            if (match.Groups["cm"].Success)
                return Number(match.Groups["cm"]);
            var fraction = match.Groups["frac"].Value;
            return (Number(match.Groups["m"]) * 100) + (int.Parse(fraction, CultureInfo.InvariantCulture) * (fraction.Length == 1 ? 10 : 1));
        });

        // "boy 65 kilo 72": metresi yazılmamış boy. Kilo da yazıyorsa okunur; yoksa "41 boy" ürünün boyu olabilir.
        if (heights.Count == 0 && KiloRegex().IsMatch(text))
            text = Take(text, ShortHeightRegex(), match => 100 + Number(match.Groups["short"]));

        return Single(heights, MaxHeightRangeCm);
    }

    private static double? ReadWeight(string text, bool hasHeight)
    {
        // Kelimeye bitişik sayı ("60 kilo") ile kelimeden sonraki ("kilom 60") arasında önce yazılan geçerlidir; kelime
        // yoksa boydan hemen sonraki sayı kilodur ("165 60", "158/72").
        var before = WeightBeforeRegex().Matches(text);
        var after = WeightAfterRegex().Matches(text);
        var useAfter = after.Count > 0 && (before.Count == 0 || after[0].Index < before[0].Index);
        var weights = useAfter ? Weights(after) : Weights(before);
        if (weights.Count == 0)
            weights = useAfter ? Weights(before) : Weights(after);
        if (weights.Count == 0 && hasHeight)
            weights = Weights(WeightBareRegex().Matches(text));

        return Single(weights, MaxWeightRangeKg);
    }

    /// <summary>İkinci sayı aralığın ucu değilse ("kilom 55 90 bel") kiloya bitişik olan alınır.</summary>
    private static List<double> Weights(IEnumerable<Match> matches)
        => matches.Select(match =>
        {
            var main = Number(match.Groups["kg"]);
            if (!match.Groups["other"].Success)
                return main;
            var other = Number(match.Groups["other"]);
            return Math.Abs(other - main) <= MaxWeightRangeKg ? (main + other) / 2 : main;
        }).Where(weight => weight is >= MinWeightKg and <= MaxWeightKg).ToList();

    /// <summary>Aynı bilgi birbirinden uzak iki değerle geçiyorsa (iki kişi için soru) hangisi olduğu bilinemez.</summary>
    private static double? Single(List<double> values, double maxRange)
        => values.Count == 0 || values.Max() - values.Min() > maxRange ? null : (values.Max() + values.Min()) / 2;

    private static string? ReadPreference(string text)
    {
        var slim = SlimRegex().IsMatch(text);
        var loose = LooseRegex().IsMatch(text);
        return slim == loose ? null : slim ? SizePreferences.Slim : SizePreferences.Loose;
    }

    private static double Number(Group group) => double.Parse(group.Value, CultureInfo.InvariantCulture);

    /// <summary>Sayının başı: önünde rakam ya da ondalık ayırıcı yok ("1.65" içindeki 65 ayrı sayı değildir; ".58 kilo" öyledir).</summary>
    private const string Start = @"(?<!\d)(?<!\d[.,:])";
    private const string Kilo = @"(?:k[iı]?lo\w*|kili\b|kiol?\b|kl\b|kg\w*|kq\w*|cek[iı]\w*)";
    private const string AfterKilo = Kilo + @"\s*(?:d[ae]\s+)?[:=.,]?\s*)";
    /// <summary>Önündeki kelimeye göre kilo olan sayı alınmaz ("kilo 58 basen 103" içindeki 58).</summary>
    private const string NotKilo = "(?<!" + AfterKilo;
    private const string Separator = @"\s*(?:-|/|,|ile|ila|veya|ya\s?da|\s)\s*";

    [GeneratedRegex(@"\bhamile|\bgebe")]
    private static partial Regex PregnancyRegex();

    [GeneratedRegex(@"(?<!\d)\d{2,3}\s?/?\s?[a-e]\b(?=\s*(?:gogus|sutyen|beden|kap|takiyo|kullan|,|$))")]
    private static partial Regex BraSizeRegex();

    [GeneratedRegex(Start + NotKilo + @"(?:(?<first>\d{2})\s*(?:,|/|-|ya\s*da|veya|m[iu]|\s)\s*)?(?<size>[3-5][02468])\s*(?:be?d[ea]?n|bdn|benden|bed\b|razmer|numara)\w*")]
    private static partial Regex SizeNumberRegex();

    [GeneratedRegex(@"(?<![a-z])(?<word>gogu?s|bel(?:im|i)?(?![a-z])|basen|kalca)[a-z]*\s*(?:olcu\w*|cevre\w*|genislig\w*)?\s*(?:(?:ise|d[ae])\b|[:=])?\s*(?<cm>\d{2,3})(?!\d)(?:\s*-\s*\d{2,3}(?!\d))?(?:\s*cm\b)?")]
    private static partial Regex GirthAfterWordRegex();

    [GeneratedRegex(Start + NotKilo + @"(?<cm>\d{2,3})\s*(?:cm)?\s*(?<word>gogu?s|bel(?:im|i)?(?![a-z])|basen|kalca)[a-z]*")]
    private static partial Regex GirthBeforeWordRegex();

    /// <summary>"bir 65 boy"; "bir 65 kilo" değil.</summary>
    [GeneratedRegex(@"\bbir\s*(?:1\s+)?(?=[4-9]\d(?!\d)(?!\s*" + Kilo + "))")]
    private static partial Regex SpokenOneRegex();

    /// <summary>1.65, 1,65, 1:65, 1/65, 1 65, 1.7 (metre) ya da 165 (santimetre).</summary>
    [GeneratedRegex(Start + @"(?:(?<m>1)\s?[.,:;'’/]{1,2}\s?(?<frac>\d{2}|\d)(?!\d)|(?<m>1)\s(?<frac>[4-9]\d)(?!\d)|(?<cm>1[4-9]\d|20\d)(?!\d))(?:\s*(?:cm|mt|m|metre|santim\w*)\b)?")]
    private static partial Regex HeightRegex();

    [GeneratedRegex(Start + @"(?<!(?<!\d\s*)" + AfterKilo + @"(?<short>[4-9]\d)\s*boy(?:um|lu|und\w*)?\b|\bboy(?:um)?\b\s*[:.,]?\s*(?<short>[4-9]\d)(?!\d)(?!\s*(?:cm|" + Kilo + @"\s*(?:[^\d\s]|$)))")]
    private static partial Regex ShortHeightRegex();

    [GeneratedRegex(Kilo)]
    private static partial Regex KiloRegex();

    [GeneratedRegex(@"(?:" + Start + @"(?<other>\d{2,3})(?:[.,]\d{1,2})?" + Separator + ")?" + Start + @"(?<kg>\d{2,3})(?!\d)(?:[.,]\d{1,2})?\s*" + Kilo)]
    private static partial Regex WeightBeforeRegex();

    [GeneratedRegex(Kilo + @"\s*(?:d[ae]\b|ise\b)?\s*[:=,.]?\s*(?<kg>\d{2,3})(?!\d)(?:[.,]\d{1,2}(?!\d))?(?:" + Separator + @"(?<other>\d{2,3})(?!\d))?")]
    private static partial Regex WeightAfterRegex();

    [GeneratedRegex(@"#\s*(?:boy\w*)?\s*(?:ve\b)?\s*[/,;.-]?\s*(?<kg>\d{2,3})(?!\d)(?!\s*(?:cm|tl|lira|yas))(?:\s*-\s*(?<other>\d{2,3})(?!\d))?")]
    private static partial Regex WeightBareRegex();

    private const string LooseWord = @"(?:bol|rahat|salas|genis|oversize|dokumlu)";

    [GeneratedRegex(@"\bbol\w*\s+(?:(?:olma|gelme|durma)sin\b(?!i)|(?:olma|gelme|durma)sini\s+istemi|(?:olsun|dursun|gelsin)\s+istemi)|\botur(?:sun\b|masini\s+ist[ie]y)")]
    private static partial Regex SlimRegex();

    [GeneratedRegex(@"(?<!\bne\s)\b" + LooseWord + @"\s+(?:(?:olsun|dursun|gelsin)\b(?!\s+istemi)|(?:olma|durma|gelme)sini\s+ist[ie]y|giymek\s+ist[ie]y)|\byapis(?:masin\b|sin\s+istemi|masini\s+istemi)")]
    private static partial Regex LooseRegex();
}
