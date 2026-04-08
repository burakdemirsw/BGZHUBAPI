using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Application.DTOs.ImageSearch;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Google Shopping XML feed parse ve senkronizasyon servisi.
    /// </summary>
    public sealed class XmlFeedService : IXmlFeedService
    {
        private readonly HttpClient _httpClient;
        private readonly IProductRepository _productRepo;
        private readonly IRepository<ProductEmbedding> _embeddingRepo;
        private readonly IMemoryCache _cache;
        private readonly ILogger<XmlFeedService> _logger;

        // Google Shopping XML namespace
        private static readonly XNamespace GNs = "http://base.google.com/ns/1.0";

        private static readonly TimeSpan DefaultCacheDuration = TimeSpan.FromMinutes(10);
        private const string CacheKeyPrefix = "XmlFeed:";

        public XmlFeedService(
            IHttpClientFactory httpClientFactory,
            IProductRepository productRepo,
            IRepository<ProductEmbedding> embeddingRepo,
            IMemoryCache cache,
            ILogger<XmlFeedService> logger)
        {
            _httpClient = httpClientFactory.CreateClient("XmlFeed");
            _httpClient.Timeout = TimeSpan.FromMinutes(5);
            _productRepo = productRepo;
            _embeddingRepo = embeddingRepo;
            _cache = cache;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<XmlProductDto>> ParseFeedAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(feedUrl);
            ct.ThrowIfCancellationRequested();

            var cacheKey = BuildCacheKey(feedUrl, companyId, integrationId);

            if (_cache.TryGetValue(cacheKey, out List<XmlProductDto>? cached) && cached is not null)
            {
                _logger.LogInformation(
                    "XML feed cache'den döndü. Ürün sayısı: {Count}, Key: {Key}",
                    cached.Count, cacheKey);
                return cached;
            }

            _logger.LogInformation("XML feed indiriliyor: {Url}", feedUrl);

            var xml = await _httpClient.GetStringAsync(feedUrl, ct);
            var doc = XDocument.Parse(xml);

            var products = ParseGoogleShoppingFeed(doc, companyId, integrationId).ToList();

            _cache.Set(cacheKey, products, DefaultCacheDuration);

            _logger.LogInformation(
                "XML feed parse edildi ve cache'lendi. Ürün sayısı: {Count}, TTL: {Ttl}dk",
                products.Count, DefaultCacheDuration.TotalMinutes);

            return products;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<XmlProductDto>> GetChangedProductsAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            var feedProducts = (await ParseFeedAsync(feedUrl, companyId, integrationId, ct)).ToList();

            var existingQuery = _productRepo.GetWhere(p => p.CompanyId == companyId, tracking: false);

            if (integrationId.HasValue)
            {
                existingQuery = existingQuery.Where(p => p.IntegrationUserId == integrationId);
            }

            var existingList = await existingQuery.ToListAsync(ct);

            // Unique key: CompanyId + ItemIntegrationId (öncelikli) veya CompanyId + Barcode
            var existingByIntegrationId = existingList
                .Where(p => p.ItemIntegrationId != 0)
                .ToDictionary(p => p.ItemIntegrationId, p => p.ContentHash);

            var existingByBarcode = existingList
                .Where(p => !string.IsNullOrEmpty(p.Barcode))
                .ToDictionary(p => p.Barcode!, p => p.ContentHash);

            var changedProducts = feedProducts
                .Where(fp => IsProductChanged(fp, existingByIntegrationId, existingByBarcode))
                .ToList();

            _logger.LogInformation(
                "Delta tespiti tamamlandı. Toplam: {Total}, Değişen: {Changed}",
                feedProducts.Count, changedProducts.Count);

            return changedProducts;
        }

        /// <inheritdoc />
        public async Task<SyncFeedResponse> SyncFeedAsync(
            string feedUrl,
            Guid companyId,
            Guid? IntegrationUserId = null,
            CancellationToken ct = default)
        {
            var feedProducts = (await ParseFeedAsync(feedUrl, companyId, IntegrationUserId, ct)).ToList();
            var errors = new List<string>();
            int newCount = 0;
            int updatedCount = 0;
            int stockChangedCount = 0;

            var existingQuery = _productRepo.GetWhere(p => p.CompanyId == companyId, tracking: true);

            if (IntegrationUserId.HasValue)
            {
                existingQuery = existingQuery.Where(p => p.IntegrationUserId == IntegrationUserId);
            }

            var existingList = await existingQuery.ToListAsync(ct);

            // Unique key lookup: CompanyId + ItemIntegrationId veya CompanyId + Barcode
            var existingByIntegrationId = existingList
                .Where(p => p.ItemIntegrationId != 0)
                .ToDictionary(p => p.ItemIntegrationId, p => p);

            var existingByBarcode = existingList
                .Where(p => !string.IsNullOrEmpty(p.Barcode))
                .ToDictionary(p => p.Barcode!, p => p);

            // Feed'den gelen ürünlerde de duplicate olabilir
            var processedKeys = new HashSet<string>();

            foreach (var feedProduct in feedProducts)
            {
                // Unique key: önce ItemIntegrationId, sonra Barcode
                var uniqueKey = feedProduct.ItemIntegrationId != 0 
                    ? $"INT:{feedProduct.ItemIntegrationId}" 
                    : !string.IsNullOrEmpty(feedProduct.Barcode) 
                        ? $"BAR:{feedProduct.Barcode}" 
                        : null;

                if (string.IsNullOrEmpty(uniqueKey))
                {
                    errors.Add($"Ürün atlandı - ItemIntegrationId veya Barcode gerekli: {feedProduct.ProductCode}");
                    continue;
                }

                // Aynı key'i tekrar işleme
                if (!processedKeys.Add(uniqueKey))
                    continue;

                try
                {
                    ct.ThrowIfCancellationRequested();

                    // Önce ItemIntegrationId ile ara, yoksa Barcode ile ara
                    Product? existing = null;
                    if (feedProduct.ItemIntegrationId != 0 && 
                        existingByIntegrationId.TryGetValue(feedProduct.ItemIntegrationId, out var byIntId))
                    {
                        existing = byIntId;
                    }
                    else if (!string.IsNullOrEmpty(feedProduct.Barcode) && 
                             existingByBarcode.TryGetValue(feedProduct.Barcode, out var byBarcode))
                    {
                        existing = byBarcode;
                    }

                    if (existing != null)
                    {
                        // Stok değişikliği takibi
                        bool stockChanged = existing.Stock != feedProduct.Stock;

                        // Mevcut ürünü güncelle (stok, fiyat, vb. değişmiş olabilir)
                        UpdateProductFromFeed(existing, feedProduct);
                        _productRepo.Update(existing);
                        updatedCount++;

                        if (stockChanged)
                        {
                            stockChangedCount++;
                            _logger.LogDebug(
                                "Stok güncellendi: {Code} - Eski: {OldStock}, Yeni: {NewStock}",
                                feedProduct.ProductCode, existing.Stock, feedProduct.Stock);
                        }
                    }
                    else
                    {
                        var newProduct = CreateProductFromFeed(feedProduct, companyId, IntegrationUserId);
                        await _productRepo.AddAsync(newProduct);
                        newCount++;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"Ürün işlenirken hata: {feedProduct.ProductCode} - {ex.Message}");
                    _logger.LogError(ex, "Ürün sync hatası: {Code}", feedProduct.ProductCode);
                }
            }

            await _productRepo.SaveChangesAsync();

            // Sync sonrası cache'i temizle (DB artık güncel)
            InvalidateFeedCache(feedUrl, companyId, IntegrationUserId);

            _logger.LogInformation(
                "Feed sync tamamlandı. Yeni: {New}, Güncellenen: {Updated}, Stok Değişen: {StockChanged}, Hata: {Errors}",
                newCount, updatedCount, stockChangedCount, errors.Count);

            return new SyncFeedResponse(
                TotalInFeed: feedProducts.Count,
                NewProducts: newCount,
                UpdatedProducts: updatedCount,
                StockChangedProducts: stockChangedCount,
                IndexedProducts: 0,
                Errors: errors);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // XML FEED PARSER
        // ══════════════════════════════════════════════════════════════════════════════

        private static IEnumerable<XmlProductDto> ParseGoogleShoppingFeed(XDocument doc, Guid companyId, Guid? integrationId)
        {
            var results = new List<XmlProductDto>();

            // Ticimax formatı: Root > Urunler > Urun > UrunSecenek > Secenek
            var urunElements = doc.Descendants()
                .Where(e => e.Name.LocalName == "Urun");

            foreach (var urun in urunElements)
            {
                // Varyantlı ürün mü kontrol et (UrunSecenek/Secenek var mı?)
                var secenekler = urun.Descendants()
                    .Where(e => e.Name.LocalName == "Secenek")
                    .ToList();

                if (secenekler.Count > 0)
                {
                    // Her varyant için ayrı ürün oluştur (Ticimax formatı)
                    foreach (var secenek in secenekler)
                    {
                        var dto = ParseTicimaxVariant(urun, secenek, companyId, integrationId);
                        if (!string.IsNullOrEmpty(dto.ProductCode))
                        {
                            results.Add(dto);
                        }
                    }
                }
                else
                {
                    // Ticimax flat format: Secenek yok ama varyant bilgileri doğrudan Urun altında
                    if (!string.IsNullOrEmpty(GetElementValue(urun, "UrunKartiID")))
                    {
                        var dto = ParseTicimaxVariant(urun, urun, companyId, integrationId);
                        if (!string.IsNullOrEmpty(dto.ProductCode))
                        {
                            results.Add(dto);
                        }
                    }
                    else
                    {
                        // Google Shopping formatı
                        var dto = ParseGoogleShoppingEntry(urun, companyId, integrationId);
                        if (!string.IsNullOrEmpty(dto.ProductCode))
                        {
                            results.Add(dto);
                        }
                    }
                }
            }

            // Google Shopping formatı: entry veya item elementleri
            var otherEntries = doc.Descendants()
                .Where(e => e.Name.LocalName == "entry" || e.Name.LocalName == "item");

            foreach (var entry in otherEntries)
            {
                var dto = ParseGoogleShoppingEntry(entry, companyId, integrationId);
                if (!string.IsNullOrEmpty(dto.ProductCode))
                {
                    results.Add(dto);
                }
            }

            // Aynı Barcode veya ItemCode'a sahip tekrar eden ürünleri çıkart
            // Not: Varyantlar aynı ItemCode'u (StokKodu) paylaşabilir ama farklı Barcode'a sahiptir
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var deduplicated = new List<XmlProductDto>(results.Count);

            foreach (var dto in results)
            {
                bool isDuplicate = false;

                if (!string.IsNullOrEmpty(dto.Barcode) && !seenKeys.Add($"BAR:{dto.Barcode}"))
                    isDuplicate = true;

                // ItemCode (StokKodu) yalnızca Barcode yoksa dedup anahtarı olarak kullanılır;
                // varyantlar aynı StokKodu'nu paylaşır ama farklı Barcode'ları ile ayırt edilir.
                if (!isDuplicate && string.IsNullOrEmpty(dto.Barcode) &&
                    !string.IsNullOrEmpty(dto.ItemCode) && !seenKeys.Add($"SKU:{dto.ItemCode}"))
                    isDuplicate = true;

                if (!isDuplicate)
                    deduplicated.Add(dto);
            }

            return deduplicated;
        }

        /// <summary>
        /// Ticimax XML formatı için varyant parse eder.
        /// Her Secenek elementi ayrı bir ürün olarak döner.
        /// </summary>
        private static XmlProductDto ParseTicimaxVariant(XElement urun, XElement secenek, Guid companyId, Guid? integrationId)
        {
            // Ana ürün bilgileri (Urun elementinden)
            var productCode = GetElementValue(urun, "UrunKartiID");
            var name = GetElementValue(urun, "UrunAdi");
            var description = GetElementValue(urun, "Aciklama");
            var productUrl = GetElementValue(urun, "UrunUrl");
            var brand = GetElementValue(urun, "Marka");
            var category = GetElementValue(urun, "Kategori");
            var categoryTree = GetElementValue(urun, "KategoriTree");

            // Resimler (Resimler/Resim yapısı)
            var resimler = urun.Descendants()
                .Where(e => e.Name.LocalName == "Resim")
                .Select(e => e.Value.Trim())
                .Where(v => !string.IsNullOrEmpty(v))
                .ToList();

            var imageUrl = resimler.FirstOrDefault() ?? string.Empty;
            var additionalImages = resimler.Skip(1).ToList();

            // Aktif durumu: Secenek seviyesinde varsa onu kullan, yoksa Urun seviyesine bak
            var aktifStr = GetElementValue(secenek, "Aktif");
            if (string.IsNullOrEmpty(aktifStr) && !ReferenceEquals(secenek, urun))
                aktifStr = GetElementValue(urun, "Aktif");

            bool isActive = !aktifStr.Equals("Hayır", StringComparison.OrdinalIgnoreCase);

            // Varyant bilgileri (Secenek elementinden)
            var itemIntegrationIdStr = GetElementValue(secenek, "VaryasyonID");
            int itemIntegrationId = 0;
            int.TryParse(itemIntegrationIdStr, out itemIntegrationId);
            var itemCode = GetElementValue(secenek, "StokKodu");
            var barcode = GetElementValue(secenek, "Barkod");
            var availability = GetElementValue(secenek, "StokDurumu");

            // Stok adedi
            var stockStr = GetElementValueMultiple(secenek, "StokAdedi", "StokMiktari", "Stok", "stock", "quantity");
            int stock = 0;
            if (int.TryParse(stockStr, out var parsedStock))
            {
                stock = parsedStock;
            }
            // StokDurumu "In Stock" ise ve stok belirtilmemişse varsayılan 1
            else if (availability?.Equals("In Stock", StringComparison.OrdinalIgnoreCase) == true)
            {
                stock = 1;
            }

            // Availability yoksa Aktif + StokAdedi'nden türet
            if (string.IsNullOrEmpty(availability))
            {
                availability = isActive && stock > 0 ? "in stock" : "out of stock";
            }

            // Fiyat bilgileri
            var priceStr = GetElementValue(secenek, "SatisFiyati");
            var salePriceStr = GetElementValue(secenek, "IndirimliFiyat");
            var currencyCode = GetElementValue(secenek, "ParaBirimiKodu");

            decimal? price = null;
            if (decimal.TryParse(priceStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedPrice))
            {
                price = parsedPrice;
            }

            decimal? salePrice = null;
            if (decimal.TryParse(salePriceStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedSalePrice) && parsedSalePrice > 0)
            {
                salePrice = parsedSalePrice;
            }

            // Renk ve Beden - önce doğrudan element olarak ara (yeni Ticimax flat format)
            var color = GetElementValue(secenek, "Renk");
            if (string.IsNullOrEmpty(color))
                color = GetElementValue(urun, "Renk");

            var size = GetElementValue(secenek, "Beden");
            if (string.IsNullOrEmpty(size))
                size = GetElementValue(urun, "Beden");

            // Fallback: EkSecenekOzellik/Ozellik veya TeknikDetaylar/TeknikDetay yapısı
            if (string.IsNullOrEmpty(color) || string.IsNullOrEmpty(size))
            {
                var (ozellikColor, ozellikSize) = ParseTicimaxOzellikler(secenek);
                if (string.IsNullOrEmpty(color))
                    color = ozellikColor;
                if (string.IsNullOrEmpty(size))
                    size = ozellikSize;

                if (!ReferenceEquals(secenek, urun) && (string.IsNullOrEmpty(color) || string.IsNullOrEmpty(size)))
                {
                    var (urunColor, urunSize) = ParseTicimaxOzellikler(urun);
                    if (string.IsNullOrEmpty(color))
                        color = urunColor;
                    if (string.IsNullOrEmpty(size))
                        size = urunSize;
                }
            }

            // İsme renk ve beden ekle (varyantı ayırt etmek için)
            var fullName = name;
            if (!string.IsNullOrEmpty(color) || !string.IsNullOrEmpty(size))
            {
                var variants = new List<string>();
                if (!string.IsNullOrEmpty(color)) variants.Add(color);
                if (!string.IsNullOrEmpty(size)) variants.Add(size);
                fullName = $"{name} - {string.Join(" / ", variants)}";
            }

            // ItemGroupId olarak UrunKartiID kullan (varyantları gruplamak için)
            var itemGroupId = productCode;

            // ContentHash için secenek elementini kullan
            var contentHash = ComputeHash(secenek.ToString());

            return new XmlProductDto(
                ProductCode: productCode,
                Name: fullName,
                Description: description,
                ImageUrl: imageUrl,
                ProductUrl: productUrl,
                Brand: brand,
                Category: !string.IsNullOrEmpty(categoryTree) ? categoryTree : category,
                Price: price,
                SalePrice: salePrice,
                Currency: !string.IsNullOrEmpty(currencyCode) ? currencyCode : "TRY",
                Availability: availability,
                Condition: null,
                ItemGroupId: itemGroupId,
                Color: color,
                Size: size,
                Barcode: barcode,
                ItemCode: itemCode,
                ItemIntegrationId: itemIntegrationId,
                Stock: stock,
                IsActive: isActive,
                CompanyId: companyId,
                IntegrationId: integrationId,
                AdditionalImages: additionalImages.Count > 0 ? additionalImages : null,
                ContentHash: contentHash
            );
        }

        /// <summary>
        /// Ticimax özellik yapılarından Renk ve Beden bilgilerini parse eder.
        /// Desteklenen yapılar:
        /// - Eski: EkSecenekOzellik/Ozellik (Tanim/Deger attribute)
        /// - Yeni: TeknikDetaylar/TeknikDetay (OzellikTanim/DegerTanim child element)
        /// </summary>
        private static (string? color, string? size) ParseTicimaxOzellikler(XElement element)
        {
            string? color = null;
            string? size = null;

            // Eski format: EkSecenekOzellik/Ozellik (attribute tabanlı)
            var ozellikler = element.Descendants()
                .Where(e => e.Name.LocalName == "Ozellik");

            foreach (var ozellik in ozellikler)
            {
                var tanim = ozellik.Attribute("Tanim")?.Value?.Trim();
                var deger = ozellik.Attribute("Deger")?.Value?.Trim() ?? ozellik.Value.Trim();

                if (string.IsNullOrEmpty(tanim) || string.IsNullOrEmpty(deger))
                    continue;

                if (tanim.Equals("Renk", StringComparison.OrdinalIgnoreCase) ||
                    tanim.Equals("Color", StringComparison.OrdinalIgnoreCase))
                {
                    color = deger;
                }
                else if (tanim.Equals("Beden", StringComparison.OrdinalIgnoreCase) ||
                         tanim.Equals("Size", StringComparison.OrdinalIgnoreCase))
                {
                    size = deger;
                }
            }

            // Yeni format: TeknikDetaylar/TeknikDetay (child element tabanlı)
            if (string.IsNullOrEmpty(color) || string.IsNullOrEmpty(size))
            {
                var teknikDetaylar = element.Descendants()
                    .Where(e => e.Name.LocalName == "TeknikDetay");

                foreach (var detay in teknikDetaylar)
                {
                    var tanim = GetElementValue(detay, "OzellikTanim");
                    var deger = GetElementValue(detay, "DegerTanim");

                    if (string.IsNullOrEmpty(tanim) || string.IsNullOrEmpty(deger))
                        continue;

                    if (string.IsNullOrEmpty(color) &&
                        (tanim.Equals("Renk", StringComparison.OrdinalIgnoreCase) ||
                         tanim.Equals("Color", StringComparison.OrdinalIgnoreCase)))
                    {
                        color = deger;
                    }
                    else if (string.IsNullOrEmpty(size) &&
                             (tanim.Equals("Beden", StringComparison.OrdinalIgnoreCase) ||
                              tanim.Equals("Size", StringComparison.OrdinalIgnoreCase)))
                    {
                        size = deger;
                    }
                }
            }

            return (color, size);
        }

        /// <summary>
        /// Google Shopping XML formatı için entry/item parse eder.
        /// </summary>
        private static XmlProductDto ParseGoogleShoppingEntry(XElement entry, Guid companyId, Guid? integrationId)
        {
            // Önce Türkçe element isimlerini dene, sonra Google Shopping formatını
            var productCode = GetElementValueMultiple(entry, "UrunKodu", "UrunKartiID", "id");
            var name = GetElementValueMultiple(entry, "UrunAdi", "title");
            var description = GetElementValueMultiple(entry, "Aciklama", "description");
            var imageUrl = GetElementValueMultiple(entry, "GorselUrl", "image_link");
            var productUrl = GetElementValueMultiple(entry, "UrunUrl", "link");
            var brand = GetElementValueMultiple(entry, "Marka", "brand");
            var category = GetElementValueMultiple(entry, "Kategori", "google_product_category");
            var availability = GetElementValueMultiple(entry, "StokDurumu", "availability");
            var condition = GetElementValueMultiple(entry, "UrunDurumu", "condition");
            var itemGroupId = GetElementValueMultiple(entry, "VaryantGrupId", "item_group_id");
            var barcode = GetElementValueMultiple(entry, "Barkod", "barcode", "gtin");

            // Resimler yapısı varsa (Ticimax varyant içermeyen ürün)
            if (string.IsNullOrEmpty(imageUrl))
            {
                var resimler = entry.Descendants()
                    .Where(e => e.Name.LocalName == "Resim")
                    .Select(e => e.Value.Trim())
                    .Where(v => !string.IsNullOrEmpty(v))
                    .ToList();

                imageUrl = resimler.FirstOrDefault() ?? string.Empty;
            }

            // Fiyat parse
            var priceStr = GetElementValueMultiple(entry, "Fiyat", "SatisFiyati", "price");
            var salePriceStr = GetElementValueMultiple(entry, "IndirimliFiyat", "sale_price");
            var (price, currency) = ParsePrice(priceStr);
            var (salePrice, _) = ParsePrice(salePriceStr);

            // Renk ve Beden
            var color = GetElementValueMultiple(entry, "Renk", "color");
            var size = GetElementValueMultiple(entry, "Beden", "size");

            // Variant attributes'tan da dene (Google Shopping formatı için)
            if (string.IsNullOrEmpty(color) || string.IsNullOrEmpty(size))
            {
                var (variantColor, variantSize) = ParseVariantAttributes(entry);
                color ??= variantColor;
                size ??= variantSize;
            }

            // ItemCode (Stok kodu)
            var itemCode = GetElementValueMultiple(entry, "StokKodu", "ItemCode", "sku");

            // ItemIntegrationId (Varyasyon ID)
            var itemIntegrationIdStr = GetElementValueMultiple(entry, "VaryasyonId", "VaryasyonID", "ItemIntegrationId", "variant_id");
            int itemIntegrationId = 0;
            int.TryParse(itemIntegrationIdStr, out itemIntegrationId);

            // CompanyId ve IntegrationId XML'den parse et (opsiyonel override)
            var companyIdStr = GetElementValueMultiple(entry, "CompanyId", "SirketId", "company_id");
            var integrationIdStr = GetElementValueMultiple(entry, "IntegrationId", "EntegrasyonId", "integration_id");

            // XML'den gelen değerler varsa kullan, yoksa parametre değerlerini kullan
            Guid? xmlCompanyId = null;
            if (!string.IsNullOrEmpty(companyIdStr) && Guid.TryParse(companyIdStr, out var parsedCompanyId))
            {
                xmlCompanyId = parsedCompanyId;
            }

            Guid? xmlIntegrationId = null;
            if (!string.IsNullOrEmpty(integrationIdStr) && Guid.TryParse(integrationIdStr, out var parsedIntegrationId))
            {
                xmlIntegrationId = parsedIntegrationId;
            }

            // Additional images
            var additionalImages = entry.Elements()
                .Where(e => e.Name.LocalName == "EkGorsel" || 
                           e.Name.LocalName == "additional_image_link")
                .Select(e => e.Value.Trim())
                .Where(v => !string.IsNullOrEmpty(v))
                .ToList();

            // Resimler yapısından additional images (ilk resim hariç)
            if (additionalImages.Count == 0)
            {
                additionalImages = entry.Descendants()
                    .Where(e => e.Name.LocalName == "Resim")
                    .Select(e => e.Value.Trim())
                    .Where(v => !string.IsNullOrEmpty(v))
                    .Skip(1)
                    .ToList();
            }

            // Stok adedi
            var stockStr = GetElementValueMultiple(entry, "StokAdedi", "StokMiktari", "Stok", "stock", "quantity");
            int stock = 0;
            if (int.TryParse(stockStr, out var parsedStock))
            {
                stock = parsedStock;
            }
            // availability "in stock" ise ve stok belirtilmemişse varsayılan 1
            else if (availability?.Equals("in stock", StringComparison.OrdinalIgnoreCase) == true ||
                     availability?.Equals("In Stock", StringComparison.OrdinalIgnoreCase) == true)
            {
                stock = 1;
            }

            // Aktif durumu
            var aktifStr = GetElementValueMultiple(entry, "Aktif", "active", "is_active");
            bool isActive = !aktifStr.Equals("Hayır", StringComparison.OrdinalIgnoreCase)
                         && !aktifStr.Equals("false", StringComparison.OrdinalIgnoreCase);

            // Availability yoksa Aktif + StokAdedi'nden türet
            if (string.IsNullOrEmpty(availability))
            {
                availability = isActive && stock > 0 ? "in stock" : "out of stock";
            }

            return new XmlProductDto(
                ProductCode: productCode,
                Name: name,
                Description: description,
                ImageUrl: imageUrl,
                ProductUrl: productUrl,
                Brand: brand,
                Category: category,
                Price: price,
                SalePrice: salePrice,
                Currency: currency ?? "TRY",
                Availability: availability,
                Condition: condition,
                ItemGroupId: itemGroupId,
                Color: color,
                Size: size,
                Barcode: barcode,
                ItemCode: itemCode,
                ItemIntegrationId: itemIntegrationId,
                Stock: stock,
                IsActive: isActive,
                CompanyId: xmlCompanyId ?? companyId,
                IntegrationId: xmlIntegrationId ?? integrationId,
                AdditionalImages: additionalImages.Count > 0 ? additionalImages : null,
                ContentHash: ComputeHash(entry.ToString())
            );
        }

        private static string GetElementValueMultiple(XElement parent, params string[] localNames)
        {
            foreach (var localName in localNames)
            {
                // Önce g: namespace ile dene
                var element = parent.Element(GNs + localName);
                if (element != null && !string.IsNullOrWhiteSpace(element.Value))
                    return element.Value.Trim();

                // Sonra namespace'siz dene
                element = parent.Elements()
                    .FirstOrDefault(e => e.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase));

                if (element != null && !string.IsNullOrWhiteSpace(element.Value))
                    return element.Value.Trim();
            }

            return string.Empty;
        }

        private static string GetGoogleElement(XElement parent, string localName)
        {
            // Önce g: namespace ile dene
            var element = parent.Element(GNs + localName);
            if (element != null && !string.IsNullOrWhiteSpace(element.Value))
                return element.Value.Trim();

            // Sonra namespace'siz dene
            element = parent.Elements()
                .FirstOrDefault(e => e.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase));

            return element?.Value.Trim() ?? string.Empty;
        }

        private static string GetElementValue(XElement parent, string localName)
        {
            var element = parent.Elements()
                .FirstOrDefault(e => e.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase));

            return element?.Value.Trim() ?? string.Empty;
        }

        private static (decimal? price, string? currency) ParsePrice(string priceStr)
        {
            if (string.IsNullOrWhiteSpace(priceStr))
                return (null, null);

            // "5999.00 TRY" formatını parse et
            var parts = priceStr.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length >= 1 && decimal.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out var price))
            {
                var currency = parts.Length >= 2 ? parts[1] : "TRY";
                return (price, currency);
            }

            return (null, null);
        }

        private static (string? color, string? size) ParseVariantAttributes(XElement entry)
        {
            string? color = null;
            string? size = null;

            // additional_variant_attribute elementlerini bul
            var variantAttrs = entry.Elements()
                .Where(e => e.Name.LocalName == "additional_variant_attribute");

            foreach (var attr in variantAttrs)
            {
                var label = attr.Elements()
                    .FirstOrDefault(e => e.Name.LocalName == "label")?.Value?.Trim();
                var value = attr.Elements()
                    .FirstOrDefault(e => e.Name.LocalName == "value")?.Value?.Trim();

                if (string.IsNullOrEmpty(label) || string.IsNullOrEmpty(value))
                    continue;

                if (label.Equals("Renk", StringComparison.OrdinalIgnoreCase) ||
                    label.Equals("Color", StringComparison.OrdinalIgnoreCase))
                {
                    color = value;
                }
                else if (label.Equals("Beden", StringComparison.OrdinalIgnoreCase) ||
                         label.Equals("Size", StringComparison.OrdinalIgnoreCase))
                {
                    size = value;
                }
            }

            return (color, size);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // HELPER METHODS
        // ══════════════════════════════════════════════════════════════════════════════

        private static Product CreateProductFromFeed(XmlProductDto dto, Guid companyId, Guid? integrationId)
        {
            return new Product
            {
                Id = Guid.NewGuid(),
                ProductCode = dto.ProductCode,
                Name = dto.Name,
                Description = dto.Description,
                ImageUrl = dto.ImageUrl,
                ProductUrl = dto.ProductUrl,
                Brand = dto.Brand,
                Category = dto.Category,
                Price = dto.Price ?? 0,
                SalePrice = dto.SalePrice ?? 0,
                Currency = dto.Currency,
                Availability = dto.Availability,
                Condition = dto.Condition,
                ItemGroupId = dto.ItemGroupId,
                Color = dto.Color,
                Size = dto.Size,
                Barcode = dto.Barcode,
                ItemCode = dto.ItemCode,
                ItemIntegrationId = dto.ItemIntegrationId,
                Stock = dto.Stock,
                AdditionalImages = dto.AdditionalImages != null
                    ? JsonSerializer.Serialize(dto.AdditionalImages)
                    : null,
                ContentHash = dto.ContentHash,
                CompanyId = companyId,
                IntegrationUserId = integrationId,
                IsActive = dto.IsActive,
                LastSyncedAt = DateTime.Now,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };
        }

        private static void UpdateProductFromFeed(Product existing, XmlProductDto dto)
        {
            existing.Name = dto.Name;
            existing.Description = dto.Description;
            existing.ImageUrl = dto.ImageUrl;
            existing.ProductUrl = dto.ProductUrl;
            existing.Brand = dto.Brand;
            existing.Category = dto.Category;
            existing.Price = dto.Price ?? 0;
            existing.SalePrice = dto.SalePrice ?? 0;
            existing.Currency = dto.Currency;
            existing.Availability = dto.Availability;
            existing.Condition = dto.Condition;
            existing.ItemGroupId = dto.ItemGroupId;
            existing.Color = dto.Color;
            existing.Size = dto.Size;
            existing.Barcode = dto.Barcode;
            existing.ItemCode = dto.ItemCode;
            existing.ItemIntegrationId = dto.ItemIntegrationId;
            existing.Stock = dto.Stock;
            existing.AdditionalImages = dto.AdditionalImages != null
                ? JsonSerializer.Serialize(dto.AdditionalImages)
                : null;
            existing.ContentHash = dto.ContentHash;
            existing.IsActive = dto.IsActive;
            existing.LastSyncedAt = DateTime.Now;
            existing.UpdatedDate = DateTime.Now;
        }

        /// <summary>
        /// Ürünün değişip değişmediğini kontrol eder.
        /// Unique key: ItemIntegrationId (öncelikli) veya Barcode
        /// </summary>
        private static bool IsProductChanged(
            XmlProductDto feedProduct,
            Dictionary<int, string?> existingByIntegrationId,
            Dictionary<string, string?> existingByBarcode)
        {
            // Önce ItemIntegrationId ile kontrol
            if (feedProduct.ItemIntegrationId != 0)
            {
                if (existingByIntegrationId.TryGetValue(feedProduct.ItemIntegrationId, out var hash))
                {
                    return hash != feedProduct.ContentHash;
                }
                return true; // Yeni ürün
            }

            // Sonra Barcode ile kontrol
            if (!string.IsNullOrEmpty(feedProduct.Barcode))
            {
                if (existingByBarcode.TryGetValue(feedProduct.Barcode, out var hash))
                {
                    return hash != feedProduct.ContentHash;
                }
                return true; // Yeni ürün
            }

            // Ne ItemIntegrationId ne Barcode var - yeni ürün olarak kabul et
            return true;
        }

        private static string ComputeHash(string content)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
            return Convert.ToHexString(bytes);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SAĞLIK KONTROLÜ
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<FeedSyncHealthResponse> GetFeedSyncHealthAsync(
            string feedUrl,
            Guid companyId,
            Guid? userIntegrationId = null,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(feedUrl);
            ct.ThrowIfCancellationRequested();

            var feedProducts = (await ParseFeedAsync(feedUrl, companyId, userIntegrationId, ct)).ToList();
            int totalInFeed = feedProducts.Count;

            var dbQuery = _productRepo.GetWhere(p => p.CompanyId == companyId, tracking: false);
            if (userIntegrationId.HasValue)
            {
                dbQuery = dbQuery.Where(p => p.IntegrationUserId == userIntegrationId);
            }

            int totalInDb = await dbQuery.CountAsync(ct);

            // Feed'deki ürünlerden DB'de olmayanları Barcode bazlı hesapla
            var existingBarcodes = await dbQuery
                .Where(p => !string.IsNullOrEmpty(p.Barcode))
                .Select(p => p.Barcode!)
                .ToListAsync(ct);

            var existingBarcodeSet = new HashSet<string>(existingBarcodes, StringComparer.OrdinalIgnoreCase);

            // Barcode'u olan feed ürünlerini filtrele ve DB'de olmayanları say
            var feedProductsWithBarcode = feedProducts
                .Where(fp => !string.IsNullOrEmpty(fp.Barcode))
                .ToList();

            int missingInDb = feedProductsWithBarcode
                .Count(fp => !existingBarcodeSet.Contains(fp.Barcode!));

            // Embedding durumu
            var dbProductIds = await dbQuery.Select(p => p.Id).ToListAsync(ct);
            int totalEmbedded = await _embeddingRepo
                .GetWhere(e => dbProductIds.Contains(e.ProductId), tracking: false)
                .CountAsync(ct);

            int missingEmbeddings = totalInDb - totalEmbedded;

            int totalWithBarcode = feedProductsWithBarcode.Count;
            int matchedInDb = totalWithBarcode - missingInDb;

            // DB sync oranı (Barcode'lu feed ürünlerinin ne kadarı DB'de)
            float dbSyncRatio = totalWithBarcode > 0
                ? (float)matchedInDb / totalWithBarcode * 100f
                : 100f;

            // Embedding dahil genel oran (Barcode bazlı)
            float overallRatio = totalWithBarcode > 0
                ? (float)totalEmbedded / totalWithBarcode * 100f
                : 100f;

            string message = overallRatio >= 100f
                ? "Sistem %100 güncel."
                : overallRatio >= 80f
                    ? $"Sistem %{overallRatio:F1} güncel. {missingInDb} ürün DB'de eksik, {missingEmbeddings} embedding eksik. (Barcode bazlı: {totalWithBarcode} ürün)"
                    : $"Sistem %{overallRatio:F1} güncel. {missingInDb} ürün DB'de eksik, {missingEmbeddings} embedding eksik. Senkronizasyon gerekli. (Barcode bazlı: {totalWithBarcode} ürün)";

            _logger.LogInformation(
                "Feed sağlık kontrolü. Feed: {Feed}, DB: {Db}, Embedded: {Emb}, Oran: %{Ratio}",
                totalInFeed, totalInDb, totalEmbedded, overallRatio);

            return new FeedSyncHealthResponse(
                TotalInFeed: totalInFeed,
                TotalInDb: totalInDb,
                TotalEmbedded: totalEmbedded,
                MissingInDb: missingInDb,
                MissingEmbeddings: missingEmbeddings,
                SyncRatioPercent: MathF.Round(overallRatio, 1),
                Message: message);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // CACHE METHODS
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public void InvalidateFeedCache(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null)
        {
            var cacheKey = BuildCacheKey(feedUrl, companyId, integrationId);
            _cache.Remove(cacheKey);
            _logger.LogInformation("XML feed cache temizlendi: {Key}", cacheKey);
        }

        private static string BuildCacheKey(string feedUrl, Guid companyId, Guid? integrationId)
        {
            return integrationId.HasValue
                ? $"{CacheKeyPrefix}{companyId}:{integrationId}:{feedUrl}"
                : $"{CacheKeyPrefix}{companyId}:{feedUrl}";
        }
    }
}
