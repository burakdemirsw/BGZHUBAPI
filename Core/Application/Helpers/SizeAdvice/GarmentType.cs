#nullable enable
using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Application.Helpers.SizeAdvice;

/// <summary>Ürünün hangi ölçülere göre seçildiği.</summary>
public enum GarmentKind
{
    Top,
    Outerwear,
    Bottom,
    /// <summary>Elbise, tulum, takım: göğüs ve basen birlikte.</summary>
    Full,
    /// <summary>Ayakkabı, aksesuar, çocuk ürünü: boy ve kilodan beden önerilmez.</summary>
    Unsupported,
}

/// <summary>Ürünün türü ve cinsiyeti, kategori ve adındaki kelimelerden. Kategori addan önce gelir ("şal yaka ceket" şal değildir).</summary>
public static partial class GarmentType
{
    // Sıra önemlidir: "ceket pantolon takım" takımdır, "elbise" kelimesi geçen hırka yine elbise sayılmasın diye takım önce bakılır.
    private static readonly (GarmentKind Kind, string[] Words)[] Garments =
    [
        (GarmentKind.Full, ["takim", "takimi", "tulum", "salopet", "elbise", "elbisesi", "abiye", "mayo", "pijama"]),
        (GarmentKind.Outerwear, ["mont", "kaban", "ceket", "trenc", "trench", "trenckot", "kurk", "palto", "parka", "blazer", "yelek", "yagmurluk", "pardesu", "kap", "dis giyim"]),
        (GarmentKind.Bottom, ["pantolon", "jean", "etek", "tayt", "sort", "esofman", "jogger", "bermuda", "kot"]),
        (GarmentKind.Top, ["bluz", "gomlek", "kazak", "triko", "tisort", "tshirt", "t shirt", "body", "crop", "hirka", "suveter", "sweat", "sweatshirt", "hoodie", "bustiyer", "atlet", "tunik", "kimono", "polo"]),
    ];

    private static readonly string[] ChildWords = ["cocuk", "bebek"];

    private static readonly string[] Accessories =
    [
        "ayakkabi", "bot", "cizme", "terlik", "sandalet", "sneaker", "babet", "topuklu", "loafer", "canta", "cuzdan", "sal", "atki", "bere",
        "sapka", "kemer", "bandana", "eldiven", "corap", "kolye", "kupe", "bileklik", "yuzuk", "gozluk", "saat", "parfum", "fular", "esarp",
    ];

    private static readonly string[] FemaleWords = ["kadin", "bayan", "elbise", "etek", "bluz", "bustiyer", "abiye", "crop", "tunik"];
    private static readonly string[] MaleWords = ["erkek", "bay"];

    public static GarmentKind Of(string? productName, string? productCategory)
    {
        var category = Pad(productCategory);
        var name = Pad(productName);
        if (HasAny(category, ChildWords) || HasAny(name, ChildWords))
            return GarmentKind.Unsupported;

        return OfText(category) ?? OfText(name) ?? GarmentKind.Unsupported;
    }

    /// <summary>Ürünün adı ya da kategorisi cinsiyeti söylüyorsa erkek mi; söylemiyorsa null.</summary>
    public static bool? IsMale(string? productName, string? productCategory)
    {
        var text = Pad($"{productName} {productCategory}");
        return HasAny(text, MaleWords) ? true : HasAny(text, FemaleWords) ? false : null;
    }

    private static GarmentKind? OfText(string text)
    {
        foreach (var (kind, words) in Garments)
        {
            if (HasAny(text, words))
                return kind;
        }

        return HasAny(text, Accessories) ? GarmentKind.Unsupported : null;
    }

    private static bool HasAny(string paddedText, string[] words)
        => words.Any(word => paddedText.Contains($" {word} ", StringComparison.Ordinal));

    private static string Pad(string? value) => $" {NonWordRegex().Replace(GarmentText.Fold(value), " ").Trim()} ";

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonWordRegex();
}
