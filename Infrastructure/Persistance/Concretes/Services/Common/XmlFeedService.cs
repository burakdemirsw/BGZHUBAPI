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
        private readonly ILogger<XmlFeedService> _logger;

        // Google Shopping XML namespace
        private static readonly XNamespace GNs = "http://base.google.com/ns/1.0";

        public XmlFeedService(
            IHttpClientFactory httpClientFactory,
            IProductRepository productRepo,
            ILogger<XmlFeedService> logger)
        {
            _httpClient = httpClientFactory.CreateClient("XmlFeed");
            _httpClient.Timeout = TimeSpan.FromMinutes(5);
            _productRepo = productRepo;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<XmlProductDto>> ParseFeedAsync(
            string feedUrl,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(feedUrl);
            ct.ThrowIfCancellationRequested();

            _logger.LogInformation("XML feed indiriliyor: {Url}", feedUrl);

            var xml = await _httpClient.GetStringAsync(feedUrl, ct);
            var doc = XDocument.Parse(xml);

            var products = ParseGoogleShoppingFeed(doc);

            _logger.LogInformation("XML feed parse edildi. Ürün sayısı: {Count}", products.Count());

            return products;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<XmlProductDto>> GetChangedProductsAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            var feedProducts = (await ParseFeedAsync(feedUrl, ct)).ToList();

            var existingQuery = _productRepo.GetWhere(p => p.CompanyId == companyId, tracking: false);

            if (integrationId.HasValue)
            {
                existingQuery = existingQuery.Where(p => p.IntegrationId == integrationId);
            }

            var existingList = await existingQuery.ToListAsync(ct);

            // Unique key: CompanyId + ItemIntegrationId (öncelikli) veya CompanyId + Barcode
            var existingByIntegrationId = existingList
                .Where(p => !string.IsNullOrEmpty(p.ItemIntegrationId))
                .ToDictionary(p => p.ItemIntegrationId!, p => p.ContentHash);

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
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            var feedProducts = (await ParseFeedAsync(feedUrl, ct)).ToList();
            var errors = new List<string>();
            int newCount = 0;
            int updatedCount = 0;

            var existingQuery = _productRepo.GetWhere(p => p.CompanyId == companyId, tracking: true);

            if (integrationId.HasValue)
            {
                existingQuery = existingQuery.Where(p => p.IntegrationId == integrationId);
            }

            var existingList = await existingQuery.ToListAsync(ct);

            // Unique key lookup: CompanyId + ItemIntegrationId veya CompanyId + Barcode
            var existingByIntegrationId = existingList
                .Where(p => !string.IsNullOrEmpty(p.ItemIntegrationId))
                .ToDictionary(p => p.ItemIntegrationId!, p => p);

            var existingByBarcode = existingList
                .Where(p => !string.IsNullOrEmpty(p.Barcode))
                .ToDictionary(p => p.Barcode!, p => p);

            // Feed'den gelen ürünlerde de duplicate olabilir
            var processedKeys = new HashSet<string>();

            foreach (var feedProduct in feedProducts)
            {
                // Unique key: önce ItemIntegrationId, sonra Barcode
                var uniqueKey = !string.IsNullOrEmpty(feedProduct.ItemIntegrationId) 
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
                    if (!string.IsNullOrEmpty(feedProduct.ItemIntegrationId) && 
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
                        if (existing.ContentHash != feedProduct.ContentHash)
                        {
                            UpdateProductFromFeed(existing, feedProduct);
                            _productRepo.Update(existing);
                            updatedCount++;
                        }
                    }
                    else
                    {
                        var newProduct = CreateProductFromFeed(feedProduct, companyId, integrationId);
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

            _logger.LogInformation(
                "Feed sync tamamlandı. Yeni: {New}, Güncellenen: {Updated}, Hata: {Errors}",
                newCount, updatedCount, errors.Count);

            return new SyncFeedResponse(
                TotalInFeed: feedProducts.Count,
                NewProducts: newCount,
                UpdatedProducts: updatedCount,
                IndexedProducts: 0,
                Errors: errors);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // XML FEED PARSER
        // ══════════════════════════════════════════════════════════════════════════════

        private static IEnumerable<XmlProductDto> ParseGoogleShoppingFeed(XDocument doc)
        {
            // Urun, entry veya item elementlerini bul
            var entries = doc.Descendants()
                .Where(e => e.Name.LocalName == "Urun" || 
                           e.Name.LocalName == "entry" || 
                           e.Name.LocalName == "item");

            return entries.Select(ParseEntry).Where(p => !string.IsNullOrEmpty(p.ProductCode));
        }

        private static XmlProductDto ParseEntry(XElement entry)
        {
            // Önce Türkçe element isimlerini dene, sonra Google Shopping formatını
            var productCode = GetElementValueMultiple(entry, "UrunKodu", "id");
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

            // Fiyat parse
            var priceStr = GetElementValueMultiple(entry, "Fiyat", "price");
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
            var itemIntegrationId = GetElementValueMultiple(entry, "VaryasyonId", "VaryasyonID", "ItemIntegrationId", "variant_id");

            // Additional images
            var additionalImages = entry.Elements()
                .Where(e => e.Name.LocalName == "EkGorsel" || 
                           e.Name.LocalName == "additional_image_link")
                .Select(e => e.Value.Trim())
                .Where(v => !string.IsNullOrEmpty(v))
                .ToList();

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
                Price = dto.Price,
                SalePrice = dto.SalePrice,
                Currency = dto.Currency,
                Availability = dto.Availability,
                Condition = dto.Condition,
                ItemGroupId = dto.ItemGroupId,
                Color = dto.Color,
                Size = dto.Size,
                Barcode = dto.Barcode,
                ItemCode = dto.ItemCode,
                ItemIntegrationId = dto.ItemIntegrationId,
                AdditionalImages = dto.AdditionalImages != null
                    ? JsonSerializer.Serialize(dto.AdditionalImages)
                    : null,
                ContentHash = dto.ContentHash,
                CompanyId = companyId,
                IntegrationId = integrationId,
                IsActive = true,
                LastSyncedAt = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
            existing.Price = dto.Price;
            existing.SalePrice = dto.SalePrice;
            existing.Currency = dto.Currency;
            existing.Availability = dto.Availability;
            existing.Condition = dto.Condition;
            existing.ItemGroupId = dto.ItemGroupId;
            existing.Color = dto.Color;
            existing.Size = dto.Size;
            existing.Barcode = dto.Barcode;
            existing.ItemCode = dto.ItemCode;
            existing.ItemIntegrationId = dto.ItemIntegrationId;
            existing.AdditionalImages = dto.AdditionalImages != null
                ? JsonSerializer.Serialize(dto.AdditionalImages)
                : null;
            existing.ContentHash = dto.ContentHash;
            existing.LastSyncedAt = DateTime.UtcNow;
            existing.UpdatedDate = DateTime.UtcNow;
        }

        /// <summary>
        /// Ürünün değişip değişmediğini kontrol eder.
        /// Unique key: ItemIntegrationId (öncelikli) veya Barcode
        /// </summary>
        private static bool IsProductChanged(
            XmlProductDto feedProduct,
            Dictionary<string, string?> existingByIntegrationId,
            Dictionary<string, string?> existingByBarcode)
        {
            // Önce ItemIntegrationId ile kontrol
            if (!string.IsNullOrEmpty(feedProduct.ItemIntegrationId))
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
    }
}
