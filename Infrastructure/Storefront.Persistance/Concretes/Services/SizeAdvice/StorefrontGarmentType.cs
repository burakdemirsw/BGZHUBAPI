using System;
using System.Linq;
using Storefront.Application.DTOs.Catalog;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <summary>Ürünün hangi ölçülere göre seçildiği.</summary>
internal enum StorefrontGarmentKind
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
internal static class StorefrontGarmentType
{
    // Sıra önemlidir: "ceket pantolon takım" takımdır, "elbise" kelimesi geçen hırka yine elbise sayılmasın diye takım önce bakılır.
    private static readonly (StorefrontGarmentKind Kind, string[] Words)[] Garments =
    [
        (StorefrontGarmentKind.Full, ["takim", "takimi", "tulum", "salopet", "elbise", "elbisesi", "abiye", "mayo", "pijama"]),
        (StorefrontGarmentKind.Outerwear, ["mont", "kaban", "ceket", "trenc", "trench", "trenckot", "kurk", "palto", "parka", "blazer", "yelek", "yagmurluk", "pardesu", "kap", "dis giyim"]),
        (StorefrontGarmentKind.Bottom, ["pantolon", "jean", "etek", "tayt", "sort", "esofman", "jogger", "bermuda", "kot"]),
        (StorefrontGarmentKind.Top, ["bluz", "gomlek", "kazak", "triko", "tisort", "tshirt", "t shirt", "body", "crop", "hirka", "suveter", "sweat", "sweatshirt", "hoodie", "bustiyer", "atlet", "tunik", "kimono", "polo"]),
    ];

    private static readonly string[] ChildWords = ["cocuk", "bebek"];

    private static readonly string[] Accessories =
    [
        "ayakkabi", "bot", "cizme", "terlik", "sandalet", "sneaker", "babet", "topuklu", "loafer", "canta", "cuzdan", "sal", "atki", "bere",
        "sapka", "kemer", "bandana", "eldiven", "corap", "kolye", "kupe", "bileklik", "yuzuk", "gozluk", "saat", "parfum", "fular", "esarp",
    ];

    private static readonly string[] FemaleWords = ["kadin", "bayan", "elbise", "etek", "bluz", "bustiyer", "abiye", "crop", "tunik"];
    private static readonly string[] MaleWords = ["erkek", "bay"];

    public static StorefrontGarmentKind Of(StorefrontCatalogProductModel product)
    {
        var category = Pad(product.Category);
        var name = Pad(product.Name);
        if (HasAny(category, ChildWords) || HasAny(name, ChildWords))
            return StorefrontGarmentKind.Unsupported;

        return OfText(category) ?? OfText(name) ?? StorefrontGarmentKind.Unsupported;
    }

    /// <summary>Ürünün adı ya da kategorisi cinsiyeti söylüyorsa erkek mi; söylemiyorsa null.</summary>
    public static bool? IsMale(StorefrontCatalogProductModel product)
    {
        var text = Pad($"{product.Name} {product.Category}");
        return HasAny(text, MaleWords) ? true : HasAny(text, FemaleWords) ? false : null;
    }

    private static StorefrontGarmentKind? OfText(string text)
    {
        foreach (var (kind, words) in Garments)
        {
            if (HasAny(text, words))
                return kind;
        }

        return HasAny(text, Accessories) ? StorefrontGarmentKind.Unsupported : null;
    }

    private static bool HasAny(string paddedText, string[] words)
        => words.Any(word => paddedText.Contains($" {word} ", StringComparison.Ordinal));

    private static string Pad(string? value) => $" {StorefrontSearchText.Normalize(value)} ";
}
