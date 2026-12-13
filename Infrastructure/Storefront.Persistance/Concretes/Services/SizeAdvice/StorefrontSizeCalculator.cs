using System;
using System.Collections.Generic;
using System.Linq;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <summary>Hesabın girdisi. <see cref="Sizes"/> ürünün satıştaki bedenleri (küçükten büyüğe), <see cref="InStock"/> stokta olanların adları.</summary>
internal sealed record StorefrontSizeRequest(
    StorefrontGarmentKind Kind,
    bool IsMale,
    IReadOnlyList<StorefrontSize> Sizes,
    IReadOnlySet<string> InStock,
    StorefrontGarmentInfo Garment,
    double? HeightCm,
    double? WeightKg,
    StorefrontGirths Measured,
    string Preference,
    double SizeStepCm);

/// <summary>Seçilen beden; <see cref="Size"/> boşsa üründe uygun beden yoktur.</summary>
internal sealed record StorefrontSizeChoice(
    string? Size,
    string Confidence,
    string Summary,
    IReadOnlyList<string> Reasons,
    string? AlternativeSize = null,
    string? AlternativeNote = null);

/// <summary>
/// Beden seçimi. Önce ziyaretçinin vücut ölçülerine en yakın beden bulunur, sonra ürünün açıklamadaki ölçüsünün bu vücuda
/// yetip yetmediğine bakılır. Kumaşın ne kadar esnediği mankenden anlaşılır: ürün mankene olduysa aynı oran ziyaretçiye de olur.
/// </summary>
internal static class StorefrontSizeCalculator
{
    /// <summary>İki beden bu kadar yakınsa (cm) ziyaretçi ikisinin arasındadır.</summary>
    private const double BetweenSizesCm = 1.2;
    /// <summary>En büyük bedeni bu kadar (cm) aşan vücut ölçüsü, beden aralığının dışındadır.</summary>
    private const double AboveRangeCm = 3;
    /// <summary>Açıklamadaki ölçülerin ve vücut ölçüsünün hata payı (cm); tahmini vücut ölçüsünde daha geniştir.</summary>
    private const double MeasuredToleranceCm = 2;
    private const double EstimatedToleranceCm = 3.5;
    /// <summary>Esnek kumaş vücuttan bu oranda dar olabilir.</summary>
    private const double StretchRatio = 0.88;
    private const double RoomyEaseCm = 12;
    private const double SnugEaseCm = 3;
    private const int NoticeableHeightDifferenceCm = 8;

    public static StorefrontSizeChoice Choose(StorefrontSizeRequest request)
    {
        var body = ReadBody(request);
        if (request.Sizes is [{ IsOneSize: true } oneSize])
            return ForOneSize(request, body, oneSize);

        // Tek beden, harf bedenlerle birlikte satılıyorsa sıralamaya girmez.
        var sizes = request.Sizes.Where(s => !s.IsOneSize).ToList();
        var ranked = sizes.Select((size, index) => (Index: index, Gap: body.Gap(size.Body!.Value))).ToList();
        var nearest = ranked.MinBy(r => Math.Abs(r.Gap));
        var isAbove = nearest.Index == sizes.Count - 1 && nearest.Gap > AboveRangeCm;
        var second = ranked.Where(r => r.Index != nearest.Index).OrderBy(r => Math.Abs(r.Gap)).Select(r => ((int Index, double Gap)?)r).FirstOrDefault();
        var between = second is { } other && !isAbove && Math.Abs(other.Gap) - Math.Abs(nearest.Gap) < BetweenSizesCm ? other.Index : (int?)null;

        var index = Math.Clamp(nearest.Index + request.Garment.SizeShift, 0, sizes.Count - 1);
        var fits = sizes.Select(size => Fit(request, body, size)).ToList();
        var hasGarment = fits[index] is not null;

        // Ürünün ölçüsü yetmiyorsa yeten ilk büyük beden; o da yoksa beden değişmez, dar gelebileceği yazılır.
        var enough = Enumerable.Range(index, sizes.Count - index).Where(i => fits[i] is { IsEnough: true }).Cast<int?>().FirstOrDefault();
        var isTight = hasGarment && enough is null;
        if (enough is { } bigger)
            index = bigger;
        if (isAbove && (isTight || (!hasGarment && request.Garment.IsLoose != true)))
            return NoSize(request, body, sizes[^1]);

        var regular = index;
        if (request.Preference == StorefrontCodes.SizePreferences.Slim && !isTight && !isAbove && index > 0
            && (fits[index - 1] is { IsEnough: true } || (!hasGarment && between == index - 1)))
            index--;
        else if (request.Preference == StorefrontCodes.SizePreferences.Loose && index < sizes.Count - 1)
            index++;

        var size = sizes[index];
        var confidence = Confidence(request, body, hasGarment, isTight || isAbove, between is not null);
        var (alternative, note) = Alternative(request, sizes, fits, index, regular, between);

        return new StorefrontSizeChoice(
            size.Label,
            confidence,
            isTight ? $"Size en yakın beden {size.Label}, ama {fits[index]!.TightPart} dar gelebilir." : $"Bu üründe size {size.Label} beden öneriyoruz.",
            Reasons(request, body, size, fits[index], isAbove),
            alternative,
            note);
    }

    private static StorefrontSizeChoice ForOneSize(StorefrontSizeRequest request, Body body, StorefrontSize size)
    {
        var fit = Fit(request, body, size);
        return new StorefrontSizeChoice(
            fit is null or { IsEnough: true } ? size.Label : null,
            fit is null ? StorefrontCodes.SizeConfidences.Low : Confidence(request, body, true, false, false),
            fit switch
            {
                null => "Bu ürün tek beden; açıklamasında ölçüsü yazmadığı için size olup olmayacağını kesin söyleyemiyoruz.",
                { IsEnough: true } => "Bu ürün tek beden ve ölçülerinize göre size olur.",
                _ => $"Bu ürün tek beden ve ölçülerinize göre {fit.TightPart} dar gelebilir.",
            },
            Reasons(request, body, size, fit, isAbove: false));
    }

    private static StorefrontSizeChoice NoSize(StorefrontSizeRequest request, Body body, StorefrontSize largest)
        => new(null, StorefrontCodes.SizeConfidences.Low,
            $"Bu ürünün en büyük bedeni {largest.Label}; ölçülerinize göre dar gelebilir, bu yüzden önermiyoruz.",
            Reasons(request, body, largest, Fit(request, body, largest), isAbove: false));

    /// <summary>
    /// Diğer seçenek. Önerilen beden tükendiyse stokta olan ve bedene yeten komşu beden; değilse tercihe göre değişen,
    /// iki beden arasında kalan ya da bol kalıpta bir küçük beden.
    /// </summary>
    private static (string? Size, string? Note) Alternative(
        StorefrontSizeRequest request, List<StorefrontSize> sizes, List<FitResult?> fits, int index, int regular, int? between)
    {
        if (!request.InStock.Contains(sizes[index].Label))
        {
            foreach (var neighbor in new[] { index + 1, index - 1 })
            {
                if (neighbor < 0 || neighbor >= sizes.Count || !request.InStock.Contains(sizes[neighbor].Label) || fits[neighbor] is { IsEnough: false })
                    continue;
                if (neighbor < index && fits[neighbor] is null)
                    continue;
                return (sizes[neighbor].Label, $"{sizes[index].Label} tükendi; {sizes[neighbor].Label} stokta, biraz daha {(neighbor > index ? "bol" : "dar")} durur.");
            }

            return (null, null);
        }

        if (index != regular)
            return (sizes[regular].Label, index < regular ? "Daha rahat bir duruş isterseniz." : "Daha tam oturan bir duruş isterseniz.");
        if (between is { } other && other != index && fits[other] is not { IsEnough: false })
            return (sizes[other].Label, $"İki beden arasındasınız; daha {(other > index ? "rahat" : "oturan")} bir duruş isterseniz.");
        if (request.Garment.IsLoose == true && index > 0 && fits[index - 1] is { IsEnough: true })
            return (sizes[index - 1].Label, "Kalıbı bol; daha oturan bir duruş isterseniz.");
        return (null, null);
    }

    private static string Confidence(StorefrontSizeRequest request, Body body, bool hasGarment, bool isRisky, bool isBetween)
    {
        if (isRisky)
            return StorefrontCodes.SizeConfidences.Low;

        var score = body.IsMeasured ? 3 : 2;
        if (!hasGarment)
            score--;
        if (isBetween && request.Preference == StorefrontCodes.SizePreferences.Regular)
            score--;
        if (!body.IsMeasured && request is { HeightCm: { } height, WeightKg: { } weight } && !StorefrontBodyEstimator.IsReliable(height, weight))
            score--;
        return score switch
        {
            >= 3 => StorefrontCodes.SizeConfidences.High,
            2 => StorefrontCodes.SizeConfidences.Medium,
            _ => StorefrontCodes.SizeConfidences.Low,
        };
    }

    private static List<string> Reasons(StorefrontSizeRequest request, Body body, StorefrontSize size, FitResult? fit, bool isAbove)
    {
        var reasons = new List<string> { body.Describe() };
        if (fit is not null)
            reasons.Add($"{size.Label} bedende ürünün {fit.Part} çevresi yaklaşık {fit.GarmentCm:0} cm{FitText(request, fit)}.");
        else
            reasons.Add("Ürünün açıklamasında ölçüsü yazmadığı için genel beden tablosuna bakıldı.");
        if (isAbove)
            reasons.Add("Ölçüleriniz standart tabloda bu bedenin üstünde; ürünün kalıbı geniş olduğu için öneriyoruz.");

        if (request.Garment.Model is { } model)
        {
            if (model is { HeightCm: { } height, WeightKg: { } weight, WornSize: { } worn })
                reasons.Add($"{height} cm, {weight} kg olan manken {worn.ToUpperInvariant()} beden giymiş.");
            if (request.Kind is not StorefrontGarmentKind.Top && model.HeightCm is { } modelHeight && request.HeightCm is { } own
                && Math.Abs(modelHeight - own) >= NoticeableHeightDifferenceCm)
                reasons.Add($"Mankenden {Math.Abs(modelHeight - own):0} cm {(own < modelHeight ? "kısasınız; boyu sizde daha uzun" : "uzunsunuz; boyu sizde daha kısa")} durur.");
        }

        return reasons;
    }

    private static string FitText(StorefrontSizeRequest request, FitResult fit)
        => !fit.IsEnough ? "; dar gelebilir"
            : fit.EaseCm >= RoomyEaseCm ? "; rahat durur"
            : fit.EaseCm >= SnugEaseCm ? "; bedeninize tam oturur"
            : request.Garment.IsStretch == true ? "; esnek olduğu için vücudu sarar"
            : "; vücuda oturur";

    /// <summary>Ürünün bu bedeni vücuda yetiyor mu; açıklamada karşılaştırılacak ölçü yoksa null.</summary>
    private static FitResult? Fit(StorefrontSizeRequest request, Body body, StorefrontSize size)
    {
        var garment = request.Garment;
        var measured = StorefrontSizeScale.Parse(garment.MeasuredSize, request.IsMale);
        // Ölçünün hangi bedene ait olduğu yazmıyorsa en küçük bedeninkidir.
        var baseRank = measured?.Rank ?? request.Sizes[0].Rank;
        var worn = StorefrontSizeScale.Parse(garment.Model?.WornSize, request.IsMale);
        var tolerance = body.IsMeasured ? MeasuredToleranceCm : EstimatedToleranceCm;

        var parts = new List<(FitResult Result, double Shortfall)>();
        Add("göğüs", garment.Girths.Chest, body.Chest, garment.Model?.Body.Chest, isUsed: request.Kind is not StorefrontGarmentKind.Bottom);
        Add("bel", garment.Girths.Waist, body.Waist, garment.Model?.Body.Waist, isUsed: request.Kind is not StorefrontGarmentKind.Outerwear);
        Add("basen", garment.Girths.Hip, body.Hip, garment.Model?.Body.Hip, isUsed: true);
        return parts.Count == 0 ? null : parts.MaxBy(p => p.Shortfall).Result;

        void Add(string part, double? garmentCm, double? bodyCm, double? modelCm, bool isUsed)
        {
            if (!isUsed || garmentCm is not { } baseGirth || bodyCm is not { } own)
                return;

            var girth = baseGirth + (request.SizeStepCm * (size.Rank - baseRank));
            var needed = garment.IsStretch == true ? own * StretchRatio : own + EaseCm(request.Kind);
            if (modelCm is { } model && worn is not null)
                needed = Math.Min(needed, own * (baseGirth + (request.SizeStepCm * (worn.Rank - baseRank))) / model);

            var shortfall = needed - girth;
            parts.Add((new FitResult(part, girth, girth - own, shortfall <= tolerance), shortfall));
        }
    }

    /// <summary>Esnemeyen üründe rahat hareket için vücuttan fazla olması gereken çevre.</summary>
    private static double EaseCm(StorefrontGarmentKind kind) => kind switch
    {
        StorefrontGarmentKind.Outerwear => 6,
        StorefrontGarmentKind.Bottom => 1,
        _ => 2,
    };

    private static Body ReadBody(StorefrontSizeRequest request)
    {
        var estimate = request is { HeightCm: { } height, WeightKg: { } weight }
            ? StorefrontBodyEstimator.Estimate(height, weight, request.IsMale)
            : ((double Chest, double Hip)?)null;
        return new Body(
            request.Kind,
            request.Measured.Chest ?? estimate?.Chest,
            request.Measured.Waist,
            request.Measured.Hip ?? estimate?.Hip,
            request.Measured);
    }

    /// <summary>En çok zorlanan ölçü: ürünün o bedendeki çevresi ve vücuttan farkı.</summary>
    private sealed record FitResult(string Part, double GarmentCm, double EaseCm, bool IsEnough)
    {
        public string TightPart => Part switch { "göğüs" => "göğüste", "bel" => "belde", _ => "basende" };
    }

    /// <summary>Ziyaretçinin ölçüleri: girdiği ölçü, yoksa boy ve kilodan tahmin.</summary>
    private sealed record Body(StorefrontGarmentKind Kind, double? Chest, double? Waist, double? Hip, StorefrontGirths Measured)
    {
        /// <summary>Ürünün türü için belirleyici ölçüleri ziyaretçi kendisi verdi.</summary>
        public bool IsMeasured => Kind switch
        {
            StorefrontGarmentKind.Bottom => Measured.Hip is not null || Measured.Waist is not null,
            StorefrontGarmentKind.Full => Measured.Chest is not null && (Measured.Hip is not null || Measured.Waist is not null),
            _ => Measured.Chest is not null,
        };

        /// <summary>Vücudun bedenden farkı (cm); artı ise vücut bedenden büyüktür.</summary>
        public double Gap(StorefrontBodySize size)
        {
            var (chest, waist, hip) = Kind switch
            {
                StorefrontGarmentKind.Bottom => (0d, 0.4, 0.6),
                StorefrontGarmentKind.Full => (0.4, 0.2, 0.4),
                _ => (0.7, 0d, 0.3),
            };
            var parts = new[]
            {
                (Weight: Chest is null ? 0 : chest, Difference: (Chest ?? 0) - size.Chest),
                (Weight: Waist is null ? 0 : waist, Difference: (Waist ?? 0) - size.Waist),
                (Weight: Hip is null ? 0 : hip, Difference: (Hip ?? 0) - size.Hip),
            };
            return parts.Sum(p => p.Weight * p.Difference) / parts.Sum(p => p.Weight);
        }

        public bool IsUsable => Kind is StorefrontGarmentKind.Bottom ? Waist is not null || Hip is not null : Chest is not null || (Kind is StorefrontGarmentKind.Full && (Waist ?? Hip) is not null);

        public string Describe()
        {
            var given = Join(Measured.Chest, Measured.Waist, Measured.Hip);
            var estimated = Join(
                Measured.Chest is null && Kind is not StorefrontGarmentKind.Bottom ? Chest : null,
                null,
                Measured.Hip is null ? Hip : null);
            return (given, estimated) switch
            {
                ({ Length: > 0 }, { Length: > 0 }) => $"Verdiğiniz ölçü: {given}; boy ve kilonuza göre tahmin: {estimated}.",
                ({ Length: > 0 }, _) => $"Verdiğiniz ölçülere bakıldı: {given}.",
                _ => $"Boy ve kilonuza göre ölçüleriniz yaklaşık {estimated}.",
            };
        }

        private static string Join(double? chest, double? waist, double? hip)
            => string.Join(", ", new[] { ("göğüs", chest), ("bel", waist), ("basen", hip) }.Where(p => p.Item2 is not null).Select(p => $"{p.Item1} {p.Item2:0} cm"));
    }

    /// <summary>Verilen ölçüler bu tür ürün için yeterli mi (boy ve kilo ya da belirleyici ölçü).</summary>
    public static bool HasEnoughInput(StorefrontGarmentKind kind, double? heightCm, double? weightKg, StorefrontGirths measured)
        => (heightCm is not null && weightKg is not null)
            || new Body(kind, measured.Chest, measured.Waist, measured.Hip, measured).IsUsable;
}
