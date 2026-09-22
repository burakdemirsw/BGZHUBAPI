using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.Services;
using Wms.Persistance.Concretes.Services.OrderImport;

namespace Wms.Persistance.Concretes.Services.ItemImport.Adapters
{
    /// <summary>
    /// Hepsiburada katalog ürünlerini WMS ürün aktarım modeline çevirir. Hepsiburada'da her katalog kaydı bir varyanttır
    /// (satıcı SKU + barkod); aynı variantGroupId'ye bağlı kayıtlar tek ürün kartında birleştirilir. Rengin ve bedenin
    /// hangi özellikten okunacağı WMS ayarlarındaki anahtar kelimelerle anlaşılır (ItemImport.ColorVariantKeywords / SizeVariantKeywords).
    /// </summary>
    public sealed class HepsiburadaItemSourceAdapter : IWmsItemSourceAdapter
    {
        private const string Provider = "hepsiburada";

        // Tarih taramasında her ürün için bir katalog isteği atılır; Hepsiburada katalog sayfası en fazla 100'dür.
        private const int PageSize = 100;

        private static readonly string[] InactiveStatusKeywords = ["REJECT", "BLOCK", "PASSIVE", "DELETE", "ARCHIVE"];

        private readonly IHepsiburadaService _hepsiburadaService;
        private readonly IWmsSettingService _settingService;

        public HepsiburadaItemSourceAdapter(IHepsiburadaService hepsiburadaService, IWmsSettingService settingService)
        {
            _hepsiburadaService = hepsiburadaService;
            _settingService = settingService;
        }

        public string ProviderCode => Provider;

        /// <summary>Hepsiburada katalog tarih taraması en fazla 31 gün kabul eder.</summary>
        public TimeSpan? MaxDateRange => TimeSpan.FromDays(31);

        /// <summary>Ürün kodu satıcı SKU'dur; "HB" ile başlıyorsa Hepsiburada SKU olarak aranır.</summary>
        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
        {
            var products = await _hepsiburadaService.GetProductsByProductCodeAsync(companyId, productCode, cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
        {
            var products = await _hepsiburadaService.GetProductsByBarcodeAsync(companyId, barcode, cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        /// <summary>
        /// Hepsiburada katalog API'sinde eklenme/düzenlenme tarihi filtresi yoktur; aralıkta sipariş alan ürünler döner,
        /// bu yüzden <paramref name="dateField"/> dikkate alınmaz. Aralık en fazla 31 gündür.
        /// </summary>
        public async Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default)
        {
            // Sözleşmede sayfa 1 tabanlı, Hepsiburada servisinde 0 tabanlıdır.
            var query = new HepsiburadaProductDateRangeQuery(startDate, endDate, Math.Max(1, page) - 1, PageSize);
            var response = await _hepsiburadaService.GetProductsByDateRangeAsync(companyId, query, cancellationToken);

            return new WmsItemSourcePage(await MapAsync(companyId, response.Products, cancellationToken), response.HasMore);
        }

        private async Task<IReadOnlyList<WmsItemImportRequest>> MapAsync(Guid companyId, IReadOnlyList<HepsiburadaCatalogProduct> products, CancellationToken ct)
        {
            if (products.Count == 0)
                return [];

            var keywords = await WmsItemSourceMapping.LoadVariantKeywordsAsync(_settingService, companyId, ct);

            // Sayfa sınırında aynı varyant iki kez gelebilir; kart başına tek varyant satırı kalır.
            return products
                .Where(p => WmsImportText.FirstNonEmpty(p.MerchantSku, p.Barcode, p.HepsiburadaSku) is not null)
                .DistinctBy(p => WmsImportText.FirstNonEmpty(p.MerchantSku, p.Barcode, p.HepsiburadaSku), StringComparer.OrdinalIgnoreCase)
                .GroupBy(p => WmsImportText.FirstNonEmpty(p.VariantGroupId, p.MerchantSku, p.Barcode, p.HepsiburadaSku)!, StringComparer.OrdinalIgnoreCase)
                .Select(group => Map(group.Key, group.ToList(), keywords.Color, keywords.Size))
                .ToList();
        }

        private static WmsItemImportRequest Map(string groupKey, List<HepsiburadaCatalogProduct> products, string[] colorKeywords, string[] sizeKeywords)
        {
            var itemCode = ResolveItemCode(groupKey, products);
            var variants = products.Select(product => MapVariant(product, colorKeywords, sizeKeywords)).ToList();

            return new WmsItemImportRequest(
                SourceProvider: Provider,
                ExternalProductId: groupKey,
                ItemCode: itemCode,
                Name: WmsImportText.Trim(products[0].ProductName) ?? itemCode,
                IsActive: variants.Any(v => v.IsActive),
                Variants: variants);
        }

        private static WmsImportItemVariant MapVariant(HepsiburadaCatalogProduct product, string[] colorKeywords, string[] sizeKeywords)
        {
            var barcode = WmsImportText.Trim(product.Barcode);

            // Renk/beden varyant özelliğidir; bazı kategorilerde ürün özelliği olarak da gelebildiği için ikincil kaynak taranır.
            return new WmsImportItemVariant(
                ExternalVariantId: WmsImportText.Trim(product.HepsiburadaSku),
                Barcodes: barcode is null ? [] : [barcode],
                ColorName: FindAttributeValue(product, colorKeywords),
                SizeName: FindAttributeValue(product, sizeKeywords),
                IsActive: !IsInactiveStatus(product.Status))
            {
                StockCode = WmsImportText.Trim(product.MerchantSku),
                ImageUrls = product.Images.Select(WmsImportText.Trim).OfType<string>().ToList()
            };
        }

        /// <summary>
        /// Hepsiburada'da model kodu yoktur. Tek varyantlı kartta satıcı SKU ürün kodudur (sipariş aktarımıyla aynı kod);
        /// çok varyantlıda SKU'ların ortak ön eki ("ABC123-SYH-M" / "ABC123-SYH-L" → ABC123-SYH), o da yoksa grup kimliği kullanılır.
        /// </summary>
        private static string ResolveItemCode(string groupKey, List<HepsiburadaCatalogProduct> products) =>
            WmsItemSourceMapping.ResolveModelCode(products.Select(p => p.MerchantSku), $"{WmsImportText.ProviderPrefix(Provider)}-{groupKey}");

        /// <summary>Anahtar kelimeler öncelik sırasıyla denenir; önce varyant, sonra kart ve ürün özelliklerine bakılır.</summary>
        private static string? FindAttributeValue(HepsiburadaCatalogProduct product, string[] keywords)
        {
            var attributes = product.VariantTypeAttributes.Concat(product.BaseAttributes).Concat(product.ProductAttributes).ToList();

            foreach (var keyword in keywords)
            {
                var value = attributes
                    .Where(a => WmsImportText.NormalizeKey(a.Name).Contains(keyword))
                    .Select(a => WmsImportText.Trim(a.Value))
                    .FirstOrDefault(v => v is not null);

                if (value is not null)
                    return value;
            }

            return null;
        }

        // Hepsiburada katalog durum değerlerini belgelemez; reddedilmiş/pasif içerenler dışındakiler aktif sayılır.
        private static bool IsInactiveStatus(string? status)
        {
            var key = WmsImportText.NormalizeKey(status);
            return key.Length > 0 && InactiveStatusKeywords.Any(k => key.Contains(k, StringComparison.Ordinal));
        }
    }
}
