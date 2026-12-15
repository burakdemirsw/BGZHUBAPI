using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Application.Helpers.SizeAdvice;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Constants;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Tahmini görselin kuralları: günlük sınırın aralığı ve günün başlangıcı, ziyaretçinin bilgilerinin denetimi ve görselin tarifi
/// (prompt). Tarife yalnız sayılar ve sabit seçenekler girer; ziyaretçinin yazdığı metin girmez.
/// </summary>
internal static partial class StorefrontTryOnRules
{
    public const int MinDailyLimit = 1;
    public const int MaxDailyLimit = 500;

    /// <summary>Kaynak olarak gönderilen ürün görseli sayısı (ön ve varsa ikinci görsel).</summary>
    public const int MaxProductImages = 2;

    /// <summary>
    /// "Hazırlanıyor" kartı bu süre sonunda sonuç gelmediyse oluşturulamadı sayılır; bu süreyi aşan bekleyen kayıt günlük sınıra ve
    /// "önceki görseliniz hazırlanıyor" denetimine sayılmaz (API yeniden açıldıysa iş yarıda kalmıştır).
    /// </summary>
    public static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(5);

    /// <summary>İşin süresi; bekleyen kartın ömründen kısadır ki sonuç kart "oluşturulamadı" demeden gelsin.</summary>
    public static readonly TimeSpan JobTimeout = TimeSpan.FromMinutes(4.5);

    /// <summary>Ziyaretçinin fotoğrafında hazırlanan görselin uzun kenarı (piksel); kısa kenar fotoğrafın oranından çıkar.</summary>
    private const int PhotoOutputLongSide = 1536;
    /// <summary>Sağlayıcının kabul ettiği en uç oran (1:3 / 3:1) ve kenarların katı.</summary>
    private const double MaxAspectRatio = 3d;
    private const int SizeStep = 16;

    /// <summary>
    /// İç çamaşırı, mayo ve gecelik ziyaretçinin fotoğrafına giydirilmez: fotoğraftaki kişi bunu istemiş olmayabilir. Bu ürünlerde
    /// görsel yine ölçülere göre bir model üzerinde hazırlanır.
    /// </summary>
    private static readonly string[] NoPhotoWords =
    [
        "mayo", "bikini", "plaj", "ic giyim", "ic camasir", "ic camasiri", "sutyen", "bralet", "bralette", "kulot", "string",
        "tanga", "boxer", "slip", "atlet", "fanila", "gecelik", "sabahlik", "pijama", "babydoll", "jartiyer", "korse", "fantezi",
        "bustiyer", "lingerie", "deniz",
    ];

    /// <summary>Türkiye saati (yaz saati uygulanmıyor).</summary>
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <summary>Türkiye gününün başlangıcı (UTC).</summary>
    public static DateTime TodayStartUtc(DateTime utcNow)
        => (utcNow + TurkeyOffset).Date - TurkeyOffset;

    /// <summary>Ürünün satıştaki bedenleri (küçükten büyüğe); tanınmayan beden adlarında boş.</summary>
    public static IReadOnlyList<string> SizesOf(IEnumerable<string> variantLabels, bool isMale)
        => SizeScale.Of(variantLabels, isMale).Where(s => !s.IsOneSize).Select(s => s.Label).ToList();

    /// <summary>Ziyaretçinin bilgileri; bedeni ürünün bedenlerinden biri değilse bırakılır, vücut tipi tanınmıyorsa yok sayılır.</summary>
    public static StorefrontTryOnInput Normalize(StorefrontTryOnInput input, IReadOnlyList<string> sizes)
    {
        Check(input.HeightCm, 130, 215, "Boyunuzu santimetre olarak yazın (örn. 165).");
        Check(input.WeightKg, 35, 200, "Kilonuzu kilogram olarak yazın (örn. 60).");
        if (input.Gender is { } gender && gender is not (SizeGenders.Female or SizeGenders.Male))
            throw StorefrontErrors.TryOnInputInvalid("Lütfen ürünü kimin giyeceğini seçin.");

        var size = sizes.FirstOrDefault(s => string.Equals(s, input.Size?.Trim(), StringComparison.OrdinalIgnoreCase));
        var bodyShape = StorefrontCodes.BodyShapes.All.Contains(input.BodyShape) ? input.BodyShape : null;
        return input with { Size = size, BodyShape = bodyShape };
    }

    /// <summary>Ürün ziyaretçinin fotoğrafına giydirilebilir mi (iç çamaşırı, mayo, gecelik değil).</summary>
    public static bool AllowsVisitorPhoto(string? productName, string? productCategory)
    {
        var text = $" {NonWordRegex().Replace(GarmentText.Fold($"{productName} {productCategory}"), " ").Trim()} ";
        return !NoPhotoWords.Any(word => text.Contains($" {word} ", StringComparison.Ordinal));
    }

    /// <summary>
    /// Ziyaretçinin fotoğrafındaki görselin boyutu: fotoğrafın oranı korunur (kırpılmasın, sündürülmesin), uzun kenar
    /// PhotoOutputLongSide; oran 1:3 ile 3:1 arasına çekilir, kenarlar 16'nın katıdır.
    /// </summary>
    public static string PhotoOutputSize(int width, int height)
    {
        var ratio = Math.Clamp((double)width / Math.Max(1, height), 1 / MaxAspectRatio, MaxAspectRatio);
        var shortSide = (int)Math.Round(PhotoOutputLongSide * Math.Min(ratio, 1 / ratio) / SizeStep) * SizeStep;
        return ratio >= 1 ? $"{PhotoOutputLongSide}x{shortSide}" : $"{shortSide}x{PhotoOutputLongSide}";
    }

    /// <summary>Gönderilen formda boy ve kilo zorunludur (ziyaretçinin fotoğrafı kullanılmıyorsa).</summary>
    public static void EnsureComplete(StorefrontTryOnInput input)
    {
        if (input.HeightCm is null)
            throw StorefrontErrors.TryOnInputInvalid("Lütfen boyunuzu yazın.");
        if (input.WeightKg is null)
            throw StorefrontErrors.TryOnInputInvalid("Lütfen kilonuzu yazın.");
    }

    /// <summary>Görselin tarifi. Sağlayıcının İngilizce tarifle daha tutarlı çalıştığı için İngilizcedir.</summary>
    public static string BuildPrompt(string productName, string? category, GarmentKind kind, bool isMale, StorefrontTryOnInput input)
    {
        var person = isMale ? "man" : "woman";
        var builder = new StringBuilder();
        builder.Append("Photorealistic e-commerce try-on preview. The reference images are product photos of \"")
            .Append(Clean(productName)).Append('"');
        if (!string.IsNullOrWhiteSpace(category))
            builder.Append(" (category: ").Append(Clean(category)).Append(')');
        builder.Append(". Create one new full-body photo of an adult ").Append(person).Append(" with these body measurements: height ")
            .Append(Number(input.HeightCm)).Append(" cm, weight ").Append(Number(input.WeightKg)).Append(" kg");
        if (DescribeShape(input.BodyShape) is { } shape)
            builder.Append(", body shape: ").Append(shape);
        builder.Append(". The ").Append(person).Append(" wears exactly the ").Append(GarmentWord(kind)).Append(" from the reference images");
        if (input.Size is { } size)
            builder.Append(" in size ").Append(size);
        builder.Append(". Keep its color, fabric, pattern, cut, length and every detail unchanged; do not redesign it or add elements. ")
            .Append("Show realistically how this garment and size would fit this body: its length relative to the height, how loose or tight it sits and where it falls. ")
            .Append("Take only this garment from the reference images; do not copy anything else from them: not the model, her other clothes, shoes, bag, jewelry, hat, pose or background. ")
            .Append(Styling(kind))
            .Append("Natural standing pose, front view, the whole body visible from head to toe, plain light grey studio background, soft even lighting. ")
            .Append("The person must be a new, generic adult who does not resemble the model in the reference photos or any real person; modest and appropriate. ")
            .Append("No text, no logos, no watermark.");
        return builder.ToString();
    }

    /// <summary>
    /// Ziyaretçinin fotoğrafındaki görselin tarifi: ilk görsel ziyaretçinin fotoğrafı, sonrakiler ürünün fotoğraflarıdır. Fotoğrafta
    /// yalnız ürünün türündeki giysi değişir; kişi, öteki giysiler ve arka plan olduğu gibi kalır.
    /// </summary>
    public static string BuildPhotoPrompt(string productName, string? category, GarmentKind kind, StorefrontTryOnInput input)
    {
        var builder = new StringBuilder();
        builder.Append("Photorealistic virtual try-on edit. The first image is a photo of a customer. The other images are product photos of \"")
            .Append(Clean(productName)).Append('"');
        if (!string.IsNullOrWhiteSpace(category))
            builder.Append(" (category: ").Append(Clean(category)).Append(')');
        builder.Append(". Edit the first image: ").Append(PhotoChange(kind));
        if (input.Size is { } size)
            builder.Append(" Show it in size ").Append(size).Append(", fitted naturally to this person's body.");
        builder.Append(" Keep the garment's color, fabric, pattern, cut, length and every detail exactly as in the product photos; do not redesign it or add elements. ")
            .Append("Show realistically how it fits this person: its length relative to their height, how loose or tight it sits and where it falls. ")
            .Append("Everything else in the first image must stay exactly the same: the person's face, hair, skin, body shape and proportions, pose, hands, ")
            .Append("all other clothing, shoes and accessories, anything they hold, the background, framing, camera angle and lighting. ")
            .Append("Do not beautify, slim, reshape or retouch the person, and do not change the image's crop. ")
            .Append("Take only the garment from the product photos; do not copy the model, her other clothes, shoes, accessories, pose or background. ")
            .Append("Keep the result modest and appropriate. No text, no logos, no watermark.");
        return builder.ToString();
    }

    /// <summary>Fotoğrafta neyin değişeceği: altlık üstü, üstlük altı, dış giyim öteki giysileri korur.</summary>
    private static string PhotoChange(GarmentKind kind) => kind switch
    {
        GarmentKind.Bottom => "replace only the lower-body garment the person is wearing (skirt, trousers or shorts) with the garment from the product photos. Keep their top exactly as it is.",
        GarmentKind.Top => "replace only the upper-body garment the person is wearing with the top from the product photos. Keep their lower-body clothing exactly as it is.",
        GarmentKind.Outerwear => "dress the person in the outerwear from the product photos, worn over their current clothes, which stay as they are.",
        _ => "replace the person's outfit (the top and lower-body garments) with the garment from the product photos. Keep their shoes and accessories as they are.",
    };

    private static string GarmentWord(GarmentKind kind) => kind switch
    {
        GarmentKind.Top => "top",
        GarmentKind.Bottom => "bottom garment",
        GarmentKind.Outerwear => "outerwear",
        _ => "garment",
    };

    /// <summary>
    /// Ürün dışındaki giysiler sade ve belli kalır ki göz ürüne gitsin ve model ürün fotoğrafındaki mankenin kıyafetini kopyalamasın
    /// (bağsız tarif edilince mankenin üstünü ve çizmesini aynen alıyordu).
    /// </summary>
    private static string Styling(GarmentKind kind) => kind switch
    {
        GarmentKind.Top or GarmentKind.Outerwear => "Pair it with plain light-blue straight jeans and plain white sneakers. ",
        GarmentKind.Bottom => "Pair it with a plain white fitted short-sleeve t-shirt and plain white sneakers. ",
        _ => "Add only plain white sneakers. ",
    };

    private static string? DescribeShape(string? bodyShape) => bodyShape switch
    {
        StorefrontCodes.BodyShapes.Balanced => "balanced proportions",
        StorefrontCodes.BodyShapes.Pear => "hips noticeably wider than the shoulders with a defined waist",
        StorefrontCodes.BodyShapes.Hourglass => "narrow defined waist with bust and hips in balance",
        StorefrontCodes.BodyShapes.Apple => "fuller midsection with slimmer legs",
        StorefrontCodes.BodyShapes.Inverted => "shoulders broader than the hips",
        StorefrontCodes.BodyShapes.Rectangle => "straight silhouette with little waist definition",
        _ => null,
    };

    /// <summary>Ürün adı mağazanın yazdığıdır; tırnak ve satır sonu tarifi bozmasın.</summary>
    private static string Clean(string text)
    {
        var cleaned = text.Replace('"', '\'').Replace('\r', ' ').Replace('\n', ' ').Trim();
        return cleaned.Length > 150 ? cleaned[..150] : cleaned;
    }

    private static string Number(decimal? value) => Math.Round(value ?? 0).ToString(CultureInfo.InvariantCulture);

    private static void Check(decimal? value, decimal min, decimal max, string message)
    {
        if (value is { } number && (number < min || number > max))
            throw StorefrontErrors.TryOnInputInvalid(message);
    }

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonWordRegex();
}
