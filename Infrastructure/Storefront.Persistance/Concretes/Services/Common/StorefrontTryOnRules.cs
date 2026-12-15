using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Application.Helpers.SizeAdvice;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Constants;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Tahmini görselin kuralları: günlük sınırın aralığı ve günün başlangıcı, ziyaretçinin bilgilerinin denetimi ve görselin tarifi
/// (prompt). Tarife yalnız sayılar ve sabit seçenekler girer; ziyaretçinin yazdığı metin girmez.
/// </summary>
internal static class StorefrontTryOnRules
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

    /// <summary>Gönderilen formda boy ve kilo zorunludur.</summary>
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
            .Append(Styling(kind))
            .Append("Natural standing pose, front view, the whole body visible from head to toe, plain light grey studio background, soft even lighting. ")
            .Append("The person must be a new, generic adult who does not resemble the model in the reference photos or any real person; modest and appropriate. ")
            .Append("No text, no logos, no watermark.");
        return builder.ToString();
    }

    private static string GarmentWord(GarmentKind kind) => kind switch
    {
        GarmentKind.Top => "top",
        GarmentKind.Bottom => "bottom garment",
        GarmentKind.Outerwear => "outerwear",
        _ => "garment",
    };

    /// <summary>Ürün dışındaki giysiler sade kalır ki göz ürüne gitsin.</summary>
    private static string Styling(GarmentKind kind) => kind switch
    {
        GarmentKind.Top or GarmentKind.Outerwear => "Pair it with simple plain neutral trousers and simple shoes. ",
        GarmentKind.Bottom => "Pair it with a simple plain neutral top and simple shoes. ",
        _ => "Add only simple neutral shoes. ",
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
}
