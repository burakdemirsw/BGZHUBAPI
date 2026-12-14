#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Caching.Memory;

namespace Extension.Persistance.Concretes.Services.OrderTracking.Providers
{
    /// <summary>
    /// Ticimax'tan önerilecek ürünler. Ürün listesi kategori / indirim bazında bütün müşteriler için ortaktır ve bir süre
    /// saklanır: her sipariş sayfası için site yeniden taranmaz.
    /// </summary>
    public sealed class TicimaxOrderRecommendationProvider : IOrderRecommendationProvider
    {
        private const string DefaultCurrency = "TRY";

        /// <summary>Siparişteki ürün, stoksuz ve görselsiz ürün elendikten sonra da yeterince ürün kalsın diye.</summary>
        private const int CandidateCount = 60;

        /// <summary>Kategorisine bakılan en fazla sipariş ürünü; her biri siteden ayrı okunur.</summary>
        private const int MaxSourceProducts = 3;

        private static readonly TimeSpan CatalogCacheDuration = TimeSpan.FromMinutes(30);

        private readonly ITicimaxService _ticimaxService;
        private readonly IMarketplaceCredentialProvider _credentialProvider;
        private readonly IMemoryCache _cache;

        public TicimaxOrderRecommendationProvider(
            ITicimaxService ticimaxService,
            IMarketplaceCredentialProvider credentialProvider,
            IMemoryCache cache)
        {
            _ticimaxService = ticimaxService;
            _credentialProvider = credentialProvider;
            _cache = cache;
        }

        /// <inheritdoc />
        public string ProviderCode => OrderTrackingProviderCodes.Ticimax;

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderRecommendedProduct>> GetAsync(
            Guid companyId,
            OrderRecommendationQuery query,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var order = await _ticimaxService.GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken);
            if (order is null)
                return [];

            var orderedCardIds = (order.Urunler ?? [])
                .Select(line => line.UrunKartiID)
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            var candidates = query.Source switch
            {
                OrderRecommendationSources.Related => await GetRelatedAsync(companyId, orderedCardIds, cancellationToken),
                OrderRecommendationSources.Discounted => await GetCatalogAsync(companyId, null, isDiscounted: true, cancellationToken),
                _ => await GetCatalogAsync(companyId, null, isDiscounted: false, cancellationToken)
            };

            return candidates
                .Where(candidate => !orderedCardIds.Contains(candidate.CardId))
                .DistinctBy(candidate => candidate.CardId)
                .Take(query.Limit)
                .Select(candidate => candidate.Product)
                .ToList();
        }

        /// <summary>
        /// Siparişteki ürünlerin kategorilerinden sırayla birer ürün: ilk ürünün kategorisi bütün yeri kaplamaz.
        /// </summary>
        private async Task<IReadOnlyList<Candidate>> GetRelatedAsync(
            Guid companyId,
            List<int> orderedCardIds,
            CancellationToken cancellationToken)
        {
            var categoryIds = new List<int>();
            foreach (var cardId in orderedCardIds.Take(MaxSourceProducts))
            {
                var cards = await _ticimaxService.GetProductsAsync(
                    companyId, new TicimaxProductQuery(ProductCardId: cardId, PageSize: 1), cancellationToken);
                if (cards.FirstOrDefault(card => card.Id == cardId) is { MainCategoryId: > 0 } card && !categoryIds.Contains(card.MainCategoryId))
                    categoryIds.Add(card.MainCategoryId);
            }

            var lists = new List<IReadOnlyList<Candidate>>();
            foreach (var categoryId in categoryIds)
                lists.Add(await GetCatalogAsync(companyId, categoryId, isDiscounted: false, cancellationToken));

            return lists
                .SelectMany(list => list.Select((candidate, index) => (candidate, index)))
                .OrderBy(item => item.index)
                .Select(item => item.candidate)
                .ToList();
        }

        /// <summary>Satıştaki, stoktaki ürünler; en yeni eklenen önce.</summary>
        private async Task<IReadOnlyList<Candidate>> GetCatalogAsync(
            Guid companyId,
            int? categoryId,
            bool isDiscounted,
            CancellationToken cancellationToken)
        {
            var cacheKey = (nameof(TicimaxOrderRecommendationProvider), companyId, categoryId, isDiscounted);
            if (_cache.TryGetValue(cacheKey, out IReadOnlyList<Candidate>? cached) && cached is not null)
                return cached;

            var siteUri = ParseSiteUri((await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken)).Require("siteurl"));
            var products = await _ticimaxService.GetProductsAsync(
                companyId,
                new TicimaxProductQuery(
                    IsActive: true, PageSize: CandidateCount, CategoryId: categoryId, IsDiscounted: isDiscounted ? true : null),
                cancellationToken);

            IReadOnlyList<Candidate> candidates = products
                .Where(product => categoryId is null || product.MainCategoryId == categoryId)
                .Select(product => Map(product, siteUri))
                .OfType<Candidate>()
                .Where(candidate => !isDiscounted || candidate.Product.ListPrice is not null)
                .ToList();

            return _cache.Set(cacheKey, candidates, CatalogCacheDuration);
        }

        /// <summary>Kartta gösterilemeyen ürün (stoksuz, fiyatsız, görselsiz, adressiz) null döner.</summary>
        private static Candidate? Map(TicimaxProductResponse product, Uri siteUri)
        {
            var variant = product.Variants
                .Where(v => v is { IsActive: true, StockQuantity: >= 1, SalePrice: > 0 })
                .MinBy(PriceOf);
            var name = product.Name?.Trim();
            if (!product.IsActive || variant is null || string.IsNullOrEmpty(name))
                return null;

            var url = ResolveUrl(siteUri, product.Url);
            var imageUrl = ResolveUrl(
                siteUri, product.Images.Append(variant.ImageUrl).FirstOrDefault(image => !string.IsNullOrWhiteSpace(image)));
            if (url is null || imageUrl is null)
                return null;

            var price = WithVat(PriceOf(variant), variant);
            var salePrice = WithVat(variant.SalePrice, variant);
            return new Candidate(
                product.Id,
                new OrderRecommendedProduct(
                    name, url, imageUrl, price, price < salePrice ? salePrice : null, NormalizeCurrency(variant.Currency)));
        }

        private static double PriceOf(TicimaxVariantResponse variant) =>
            variant.DiscountedPrice > 0 && variant.DiscountedPrice < variant.SalePrice ? variant.DiscountedPrice : variant.SalePrice;

        private static decimal WithVat(double amount, TicimaxVariantResponse variant)
        {
            // KDV oranı yüzde olarak gelir (20); bazı sitelerde kesirlidir (0,20).
            var rate = (decimal)Math.Max(variant.VatRate, 0);
            var percent = rate is > 0 and < 1 ? rate * 100 : rate;
            var value = variant.IsVatIncluded ? (decimal)amount : (decimal)amount * (1 + percent / 100);
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }

        private static Uri ParseSiteUri(string siteUrl)
        {
            var text = siteUrl.Trim();
            return new Uri(text.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? text : $"https://{text}");
        }

        /// <summary>
        /// Göreli adres sitenin adresine eklenir; http(s) olmayan adres kullanılmaz. http adres https yapılır: güvenli sayfada
        /// http görseli tarayıcı göstermez.
        /// </summary>
        private static string? ResolveUrl(Uri siteUri, string? url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(siteUri, url.Trim(), out var resolved))
                return null;
            if (resolved.Scheme == Uri.UriSchemeHttp)
                return new UriBuilder(resolved) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri.ToString();

            return resolved.Scheme == Uri.UriSchemeHttps ? resolved.ToString() : null;
        }

        private static string NormalizeCurrency(string? currency)
        {
            var code = currency?.Trim().ToUpperInvariant();
            return code is { Length: 3 } and not "YTL" ? code : DefaultCurrency;
        }

        private sealed record Candidate(int CardId, OrderRecommendedProduct Product);
    }
}
