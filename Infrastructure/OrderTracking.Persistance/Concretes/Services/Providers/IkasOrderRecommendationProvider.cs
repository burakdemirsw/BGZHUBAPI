#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Caching.Memory;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// ikas'tan önerilecek ürünler: sitenin en son eklenen ürünleri bir kez okunur ve bütün müşteriler için bir süre saklanır;
    /// "benzer ürünler" ve "indirimdekiler" bu listeden seçilir (ikas ürünü kategoriye ya da indirime göre sıralı vermez).
    /// </summary>
    public sealed class IkasOrderRecommendationProvider : IOrderRecommendationProvider
    {
        /// <summary>Taranan en yeni ürün sayısı; kategori ve indirim seçimi bunların içinden yapılır.</summary>
        private const int CatalogSize = 100;

        private readonly IIkasService _ikasService;
        private readonly IIkasCheckoutService _checkoutService;
        private readonly IMemoryCache _cache;

        public IkasOrderRecommendationProvider(IIkasService ikasService, IIkasCheckoutService checkoutService, IMemoryCache cache)
        {
            _ikasService = ikasService;
            _checkoutService = checkoutService;
            _cache = cache;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ikas;

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderRecommendedProduct>> GetAsync(
            Guid companyId,
            OrderRecommendationQuery query,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var order = (await _ikasService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken)).FirstOrDefault();
            if (order is null)
                return [];

            var orderedProductIds = order.OrderLineItems
                .Select(line => line.Variant?.ProductId?.Trim())
                .OfType<string>()
                .Where(id => id.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            var catalog = await GetCatalogAsync(companyId, cancellationToken);

            IEnumerable<Candidate> candidates = query.Source switch
            {
                OrderRecommendationSources.Related => await GetRelatedAsync(companyId, catalog, orderedProductIds, cancellationToken),
                OrderRecommendationSources.Discounted => catalog.Where(candidate => candidate.Product.ListPrice is not null),
                _ => catalog,
            };

            return candidates
                .Where(candidate => !orderedProductIds.Contains(candidate.ProductId))
                .DistinctBy(candidate => candidate.ProductId)
                .Take(query.Limit)
                .Select(candidate => candidate.Product)
                .ToList();
        }

        /// <summary>Siparişteki ürünlerin kategorilerinden, sırayla birer ürün.</summary>
        private async Task<IReadOnlyList<Candidate>> GetRelatedAsync(
            Guid companyId,
            IReadOnlyList<Candidate> catalog,
            List<string> orderedProductIds,
            CancellationToken cancellationToken)
        {
            var categories = new List<string>();
            foreach (var productId in orderedProductIds.Take(OrderRecommendationCandidates.MaxSourceProducts))
            {
                var category = catalog.FirstOrDefault(candidate => candidate.ProductId == productId)?.Category
                               ?? (await _ikasService.GetSiteProductAsync(companyId, productId, cancellationToken))?.Category;
                if (category is not null && !categories.Contains(category, StringComparer.OrdinalIgnoreCase))
                    categories.Add(category);
            }

            return OrderRecommendationCandidates.Interleave(categories.Select(category => (IReadOnlyList<Candidate>)catalog
                .Where(candidate => string.Equals(candidate.Category, category, StringComparison.OrdinalIgnoreCase))
                .ToList()));
        }

        /// <summary>Sitede görünen, stoktaki, görselli ürünler; en yeni eklenen önce.</summary>
        private async Task<IReadOnlyList<Candidate>> GetCatalogAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var cacheKey = (nameof(IkasOrderRecommendationProvider), companyId);
            if (_cache.TryGetValue(cacheKey, out IReadOnlyList<Candidate>? cached) && cached is not null)
                return cached;

            // Mağazanın adresi okunamazsa ürünün sayfasına bağlantı verilemez; öneri gösterilmez.
            var storeUrl = await _checkoutService.GetStoreUrlAsync(companyId, cancellationToken);
            if (string.IsNullOrWhiteSpace(storeUrl))
                return [];

            var siteUri = OrderRecommendationCandidates.ParseSiteUri(storeUrl);
            var page = await _ikasService.GetNewestSiteProductsAsync(companyId, CatalogSize, cancellationToken);
            IReadOnlyList<Candidate> candidates = page.Products
                .Select(product => Map(product, siteUri))
                .OfType<Candidate>()
                .ToList();

            return _cache.Set(cacheKey, candidates, OrderRecommendationCandidates.CatalogCacheDuration);
        }

        /// <summary>Kartta gösterilemeyen ürün (gizli, stoksuz, fiyatsız, görselsiz, adressiz) null döner.</summary>
        private static Candidate? Map(IkasSiteProduct product, Uri siteUri)
        {
            var variant = product.Variants
                .Where(v => v.IsActive && (v.SellIfOutOfStock || v.StockCount >= 1) && v.SellPrice > 0)
                .MinBy(PriceOf);
            var name = product.Name?.Trim();
            if (!product.IsVisible || variant is null || string.IsNullOrEmpty(name) || string.IsNullOrWhiteSpace(product.Slug))
                return null;

            var url = OrderRecommendationCandidates.ResolveUrl(siteUri, "/" + product.Slug.Trim().TrimStart('/'));
            // ikas'ta görseller varyanttadır; seçilen varyantın görseli yoksa ürünün başka bir görseli.
            var imageUrl = OrderRecommendationCandidates.ResolveAbsoluteUrl(
                variant.ImageUrls.Concat(product.Variants.SelectMany(v => v.ImageUrls)).FirstOrDefault());
            if (url is null || imageUrl is null)
                return null;

            var price = PriceOf(variant);
            return new Candidate(
                product.Id,
                product.Category,
                new OrderRecommendedProduct(
                    name, url, imageUrl, price, price < variant.SellPrice ? variant.SellPrice : null,
                    OrderRecommendationCandidates.NormalizeCurrency(variant.Currency)));
        }

        private static decimal PriceOf(IkasSiteVariant variant) =>
            variant.DiscountPrice is > 0 && variant.DiscountPrice < variant.SellPrice ? variant.DiscountPrice.Value : variant.SellPrice;

        private sealed record Candidate(string ProductId, string? Category, OrderRecommendedProduct Product);
    }
}
