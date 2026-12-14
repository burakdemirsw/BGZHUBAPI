using System;
using System.Collections.Generic;
using System.Linq;
using Storefront.Persistance.Context.Configurations;

namespace Storefront.Persistance.Concretes.Services.ProductPair;

/// <summary>Önerilebilecek ürün ve kaç siparişte birlikte alındığı.</summary>
internal sealed record StorefrontPairCandidate(string ProductId, string? Category, int OrderCount);

/// <summary>Siparişlerden birlikte alınan ürünlerin sayılması ve önerilerin sırası.</summary>
internal static class StorefrontProductPairRules
{
    /// <summary>Çok ürünlü sipariş (toptan, bayi) birlikte kullanılan ürünü göstermez; sayılmaz.</summary>
    private const int MaxProductsPerOrder = 12;

    /// <summary>Ürün başına saklanan en fazla eş (en çok birlikte alınanlar).</summary>
    private const int MaxRelatedPerProduct = 15;

    /// <summary>Çiftler iki yönlü sayılır: "elbiseyle kemer" ve "kemerle elbise".</summary>
    public static Dictionary<(string ProductId, string RelatedId), int> Count(IEnumerable<IReadOnlyList<string>> orders)
    {
        var counts = new Dictionary<(string ProductId, string RelatedId), int>();
        foreach (var order in orders)
        {
            var products = order.Where(id => id.Length <= StorefrontProductPairConfiguration.MaxProductIdLength).Distinct(StringComparer.Ordinal).ToList();
            if (products.Count is < 2 or > MaxProductsPerOrder)
                continue;

            foreach (var product in products)
            {
                foreach (var related in products.Where(p => p != product))
                    counts[(product, related)] = counts.GetValueOrDefault((product, related)) + 1;
            }
        }

        return counts
            .GroupBy(c => c.Key.ProductId, StringComparer.Ordinal)
            .SelectMany(g => g.OrderByDescending(c => c.Value).ThenBy(c => c.Key.RelatedId, StringComparer.Ordinal).Take(MaxRelatedPerProduct))
            .ToDictionary(c => c.Key, c => c.Value);
    }

    /// <summary>
    /// Başka kategoriden ürünler önce (elbisenin yanında kemer, ikinci elbiseden uygundur); her turda kategori başına bir ürün
    /// alınır ki üç öneri üç ayrı şey olsun. Aynı kategoridekiler sona kalır.
    /// </summary>
    public static IEnumerable<string> Rank(string? category, IEnumerable<StorefrontPairCandidate> candidates)
        => candidates
            .GroupBy(c => c.Category ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .SelectMany(g => g.OrderByDescending(c => c.OrderCount).Select((c, round) => (Candidate: c, Round: round)))
            .OrderBy(x => category is not null && string.Equals(x.Candidate.Category, category, StringComparison.OrdinalIgnoreCase))
            .ThenBy(x => x.Round)
            .ThenByDescending(x => x.Candidate.OrderCount)
            .ThenBy(x => x.Candidate.ProductId, StringComparer.Ordinal)
            .Select(x => x.Candidate.ProductId);
}
