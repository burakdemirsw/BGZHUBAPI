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
    /// Shopify'dan önerilecek ürünler. "Benzer ürünler" siparişteki ürünlerin türünden (Product type) seçilir; Shopify'da
    /// kategori yerine mağazanın ürüne yazdığı tür kullanılır. Listeler bütün müşteriler için ortaktır ve bir süre saklanır.
    /// Bağlantının <c>read_products</c> izni gerekir.
    /// </summary>
    public sealed class ShopifyOrderRecommendationProvider : IOrderRecommendationProvider
    {
        /// <summary>Okunan en yeni ürün sayısı (Shopify'ın tek sorguda verdiği en çok); seçim bunların içinden yapılır.</summary>
        private const int CatalogSize = 50;

        private readonly IShopifyOrderService _orderService;
        private readonly IShopifyOrderDetailService _orderDetailService;
        private readonly IShopifySiteProductService _productService;
        private readonly IMemoryCache _cache;

        public ShopifyOrderRecommendationProvider(
            IShopifyOrderService orderService,
            IShopifyOrderDetailService orderDetailService,
            IShopifySiteProductService productService,
            IMemoryCache cache)
        {
            _orderService = orderService;
            _orderDetailService = orderDetailService;
            _productService = productService;
            _cache = cache;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Shopify;

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderRecommendedProduct>> GetAsync(
            Guid companyId,
            OrderRecommendationQuery query,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var order = await _orderService.FindOrderAsync(companyId, query.OrderNumber, cancellationToken);
            if (order is null)
                return [];

            var lines = await _orderDetailService.GetLineProductsAsync(companyId, order.Id, cancellationToken);
            var orderedProductIds = lines.Select(line => line.ProductId).OfType<string>().ToHashSet(StringComparer.Ordinal);

            IEnumerable<Candidate> candidates = query.Source switch
            {
                OrderRecommendationSources.Related => await GetRelatedAsync(companyId, lines, cancellationToken),
                OrderRecommendationSources.Discounted => (await GetCatalogAsync(companyId, null, cancellationToken))
                    .Where(candidate => candidate.Product.ListPrice is not null),
                _ => await GetCatalogAsync(companyId, null, cancellationToken),
            };

            return candidates
                .Where(candidate => !orderedProductIds.Contains(candidate.ProductId))
                .DistinctBy(candidate => candidate.ProductId)
                .Take(query.Limit)
                .Select(candidate => candidate.Product)
                .ToList();
        }

        /// <summary>Siparişteki ürünlerin türlerinden, sırayla birer ürün.</summary>
        private async Task<IReadOnlyList<Candidate>> GetRelatedAsync(
            Guid companyId,
            IReadOnlyList<ShopifyOrderLineProduct> lines,
            CancellationToken cancellationToken)
        {
            var productTypes = lines
                .Select(line => line.ProductType)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(OrderRecommendationCandidates.MaxSourceProducts)
                .ToList();

            var lists = new List<IReadOnlyList<Candidate>>();
            foreach (var productType in productTypes)
                lists.Add(await GetCatalogAsync(companyId, productType, cancellationToken));

            return OrderRecommendationCandidates.Interleave(lists);
        }

        /// <summary>Satıştaki, stoktaki, görselli ürünler; en yeni eklenen önce. Tür verilirse yalnız o türden.</summary>
        private async Task<IReadOnlyList<Candidate>> GetCatalogAsync(Guid companyId, string? productType, CancellationToken cancellationToken)
        {
            var cacheKey = (nameof(ShopifyOrderRecommendationProvider), companyId, productType?.ToUpperInvariant());
            if (_cache.TryGetValue(cacheKey, out IReadOnlyList<Candidate>? cached) && cached is not null)
                return cached;

            var products = await _productService.GetNewestAsync(companyId, productType, CatalogSize, cancellationToken);
            IReadOnlyList<Candidate> candidates = products.Items
                .Select(product => Map(product, products.CurrencyCode))
                .OfType<Candidate>()
                .ToList();

            return _cache.Set(cacheKey, candidates, OrderRecommendationCandidates.CatalogCacheDuration);
        }

        /// <summary>Kartta gösterilemeyen ürün (yayında değil, stoksuz, fiyatsız, görselsiz) null döner.</summary>
        private static Candidate? Map(ShopifySiteProduct product, string currencyCode)
        {
            var variant = product.Variants
                .Where(v => v.IsAvailable && (v.SellsWithoutStock || v.Quantity >= 1) && v.Price > 0)
                .MinBy(v => v.Price);
            var url = OrderRecommendationCandidates.ResolveAbsoluteUrl(product.Url);
            var imageUrl = OrderRecommendationCandidates.ResolveAbsoluteUrl(product.ImageUrl);
            if (!product.IsOnSale || variant is null || url is null || imageUrl is null)
                return null;

            return new Candidate(
                product.Id,
                new OrderRecommendedProduct(
                    product.Title, url, imageUrl, variant.Price,
                    variant.CompareAtPrice > variant.Price ? variant.CompareAtPrice : null,
                    OrderRecommendationCandidates.NormalizeCurrency(currencyCode)));
        }

        private sealed record Candidate(string ProductId, OrderRecommendedProduct Product);
    }
}
