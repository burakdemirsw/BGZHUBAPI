#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OrderTracking.Persistance.Concretes.Services.Providers
{
    /// <summary>
    /// Önerilecek ürünlerin sitelerde ortak kuralları: adres ve görsel https olur, para birimi ISO koddur, birden çok kategoriden
    /// gelen listeler sırayla birer ürün alınarak birleşir (ilk kategori bütün yeri kaplamaz).
    /// </summary>
    internal static class OrderRecommendationCandidates
    {
        public const string DefaultCurrency = "TRY";

        /// <summary>Siteler ürün listesini her sipariş sayfası için yeniden taramasın diye listeler bu süre saklanır.</summary>
        public static readonly TimeSpan CatalogCacheDuration = TimeSpan.FromMinutes(30);

        /// <summary>Kategorisine bakılan en fazla sipariş ürünü; her biri siteden ayrı okunur.</summary>
        public const int MaxSourceProducts = 3;

        public static Uri ParseSiteUri(string siteUrl)
        {
            var text = siteUrl.Trim();
            return new Uri(text.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? text : $"https://{text}");
        }

        /// <summary>
        /// Göreli adres sitenin adresine eklenir; http(s) olmayan adres kullanılmaz. http adres https yapılır: güvenli sayfada
        /// http görseli tarayıcı göstermez.
        /// </summary>
        public static string? ResolveUrl(Uri siteUri, string? url)
            => string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(siteUri, url.Trim(), out var resolved) ? null : Secure(resolved);

        /// <summary>Tam adres (görsel sunucusu gibi sitenin dışındaki adres); http(s) değilse null.</summary>
        public static string? ResolveAbsoluteUrl(string? url)
            => string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var resolved) ? null : Secure(resolved);

        public static string NormalizeCurrency(string? currency)
        {
            var code = currency?.Trim().ToUpperInvariant();
            return code is { Length: 3 } and not "YTL" ? code : DefaultCurrency;
        }

        /// <summary>Listelerden sırayla birer öğe: önce her listenin ilki, sonra ikincisi…</summary>
        public static List<T> Interleave<T>(IEnumerable<IReadOnlyList<T>> lists)
            => lists
                .SelectMany(list => list.Select((item, index) => (item, index)))
                .OrderBy(entry => entry.index)
                .Select(entry => entry.item)
                .ToList();

        private static string? Secure(Uri uri)
        {
            if (uri.Scheme == Uri.UriSchemeHttp)
                return new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri.ToString();

            return uri.Scheme == Uri.UriSchemeHttps ? uri.ToString() : null;
        }
    }
}
