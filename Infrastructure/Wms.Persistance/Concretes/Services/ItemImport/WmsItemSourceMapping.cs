using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.Services;
using Wms.Persistance.Concretes.Services.OrderImport;

namespace Wms.Persistance.Concretes.Services.ItemImport
{
    /// <summary>Renk ve beden varyant tipini tanıyan anahtar kelimeler (NormalizeKey biçiminde).</summary>
    internal sealed record WmsVariantKeywords(string[] Color, string[] Size);

    /// <summary>
    /// Ürün adaptörlerinin ortak çeviri kuralları: renk/beden anahtar kelimelerinin WMS ayarlarından okunması
    /// ve varyant stok kodlarından model (ürün) kodunun çıkarılması.
    /// </summary>
    internal static class WmsItemSourceMapping
    {
        private const string ColorKeywordsSettingKey = "ItemImport.ColorVariantKeywords";
        private const string SizeKeywordsSettingKey = "ItemImport.SizeVariantKeywords";

        // Ayar tanımı kurulmamışsa kullanılan yedek (AddWmsItemImportSettings.sql'deki varsayılanla aynı).
        private const string DefaultColorKeywords = "renk,color,colour";
        private const string DefaultSizeKeywords = "beden,size,numara,olcu";

        private const int MaxItemCodeLength = 100;
        private const int MinModelCodeLength = 2;
        private static readonly char[] CodeSeparators = ['-', '_', '.', '/', ' '];

        /// <summary>Şirketin renk/beden anahtar kelimelerini okur; değer yoksa varsayılanlar kullanılır.</summary>
        public static async Task<WmsVariantKeywords> LoadVariantKeywordsAsync(IWmsSettingService settingService, Guid companyId, CancellationToken ct)
        {
            var settings = await settingService.GetValuesAsync(companyId, [ColorKeywordsSettingKey, SizeKeywordsSettingKey], ct);
            return new WmsVariantKeywords(
                SplitKeywords(settings.GetValueOrDefault(ColorKeywordsSettingKey) ?? DefaultColorKeywords),
                SplitKeywords(settings.GetValueOrDefault(SizeKeywordsSettingKey) ?? DefaultSizeKeywords));
        }

        /// <summary>Özellik / varyant tipi adı anahtar kelimelerden birini içeriyor mu.</summary>
        public static bool MatchesKeyword(string? name, string[] keywords)
        {
            var key = WmsImportText.NormalizeKey(name);
            return key.Length > 0 && keywords.Any(key.Contains);
        }

        /// <summary>
        /// Varyant stok kodlarından model kodunu çıkarır: tek kod varsa kendisi, birden fazlaysa son ayraçta kesilen
        /// ortak ön ek ("ABC123-SYH-M", "ABC123-SYH-L" → "ABC123-SYH"). Ortak ön ek yoksa <paramref name="fallback"/> döner.
        /// </summary>
        public static string ResolveModelCode(IEnumerable<string?> stockCodes, string fallback)
        {
            var codes = stockCodes
                .Select(WmsImportText.Trim)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (codes.Count == 1)
                return WmsImportText.Truncate(codes[0], MaxItemCodeLength)!;

            if (codes.Count > 1)
            {
                var prefix = codes.Aggregate(CommonPrefix);
                var lastSeparator = prefix.LastIndexOfAny(CodeSeparators);
                var modelCode = lastSeparator > 0 ? prefix[..lastSeparator].TrimEnd(CodeSeparators) : string.Empty;
                if (modelCode.Length >= MinModelCodeLength)
                    return WmsImportText.Truncate(modelCode, MaxItemCodeLength)!;
            }

            return WmsImportText.Truncate(fallback, MaxItemCodeLength)!;
        }

        /// <summary>
        /// Sitenin fiyatlarından satış ve liste fiyatını çıkarır: indirimli fiyat sıfırdan büyük ve normal fiyattan düşükse
        /// satış fiyatı odur; liste fiyatı indirimsiz fiyattır. Sıfır ya da boş fiyat yazılmaz (null döner).
        /// </summary>
        public static (decimal? Sale, decimal? List) ResolvePrices(decimal? price, decimal? discounted)
        {
            var list = price is > 0 ? Math.Round(price.Value, 4) : (decimal?)null;
            var sale = discounted is > 0 && (list is null || discounted < list) ? Math.Round(discounted.Value, 4) : list;
            return (sale, list);
        }

        private static string CommonPrefix(string left, string right)
        {
            var length = 0;
            var max = Math.Min(left.Length, right.Length);
            while (length < max && char.ToUpperInvariant(left[length]) == char.ToUpperInvariant(right[length]))
                length++;

            return left[..length];
        }

        // Anahtar kelimeler özellik adıyla aynı biçime (büyük harf, Türkçe karaktersiz) indirilir.
        private static string[] SplitKeywords(string keywords) =>
            keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(WmsImportText.NormalizeKey)
                .Where(k => k.Length > 0)
                .Distinct()
                .ToArray();
    }
}
