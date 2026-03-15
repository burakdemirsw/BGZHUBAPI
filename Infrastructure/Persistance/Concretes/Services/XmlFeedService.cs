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
        private readonly IRepository<Product> _productRepo;
        private readonly ILogger<XmlFeedService> _logger;

        // Google Shopping XML namespace
        private static readonly XNamespace GNs = "http://base.google.com/ns/1.0";

        public XmlFeedService(
            IHttpClientFactory httpClientFactory,
            IRepository<Product> productRepo,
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
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            var feedProducts = (await ParseFeedAsync(feedUrl, ct)).ToList();

            var existingQuery = _productRepo.GetAll(tracking: false);

            if (integrationId.HasValue)
            {
                existingQuery = existingQuery.Where(p => p.IntegrationId == integrationId);
            }

            // Aynı ProductCode farklı Brand'de olabilir, key = ProductCode + Brand
            var existingList = await existingQuery.ToListAsync(ct);
            var existingHashes = existingList
                .GroupBy(p => GetProductKey(p.ProductCode, p.Brand))
                .ToDictionary(g => g.Key, g => g.First().ContentHash);

            var changedProducts = feedProducts
                .GroupBy(fp => GetProductKey(fp.ProductCode, fp.Brand))
                .Select(g => g.First()) // Duplicate'leri temizle
                .Where(fp =>
                    !existingHashes.TryGetValue(GetProductKey(fp.ProductCode, fp.Brand), out var hash) ||
                    hash != fp.ContentHash)
                .ToList();

            _logger.LogInformation(
                "Delta tespiti tamamlandı. Toplam: {Total}, Değişen: {Changed}",
                feedProducts.Count, changedProducts.Count);

            return changedProducts;
        }

        /// <inheritdoc />
        public async Task<SyncFeedResponse> SyncFeedAsync(
            string feedUrl,
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            var feedProducts = (await ParseFeedAsync(feedUrl, ct)).ToList();
            var errors = new List<string>();
            int newCount = 0;
            int updatedCount = 0;

            var existingQuery = _productRepo.GetAll(tracking: true);

            if (integrationId.HasValue)
            {
                existingQuery = existingQuery.Where(p => p.IntegrationId == integrationId);
            }

            // Aynı ProductCode farklı Brand'de olabilir, key = ProductCode + Brand
            var existingList = await existingQuery.ToListAsync(ct);
            var existingProducts = existingList
                .GroupBy(p => GetProductKey(p.ProductCode, p.Brand))
                .ToDictionary(g => g.Key, g => g.First());

            // Feed'den gelen ürünlerde de duplicate olabilir
            var processedKeys = new HashSet<string>();

            foreach (var feedProduct in feedProducts)
            {
                var key = GetProductKey(feedProduct.ProductCode, feedProduct.Brand);

                // Aynı key'i tekrar işleme
                if (!processedKeys.Add(key))
                    continue;

                try
                {
                    ct.ThrowIfCancellationRequested();

                    if (existingProducts.TryGetValue(key, out var existing))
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
                        var newProduct = CreateProductFromFeed(feedProduct, integrationId);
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
        // GOOGLE SHOPPING FEED PARSER
        // ══════════════════════════════════════════════════════════════════════════════

        private static IEnumerable<XmlProductDto> ParseGoogleShoppingFeed(XDocument doc)
        {
            // entry veya item elementlerini bul
            var entries = doc.Descendants()
                .Where(e => e.Name.LocalName == "entry" || e.Name.LocalName == "item");

            return entries.Select(ParseEntry).Where(p => !string.IsNullOrEmpty(p.ProductCode));
        }

        private static XmlProductDto ParseEntry(XElement entry)
        {
            // g: prefix'li veya prefix'siz elementleri ara
            var productCode = GetGoogleElement(entry, "id");
            var name = GetGoogleElement(entry, "title");
            var description = GetElementValue(entry, "description");
            var imageUrl = GetGoogleElement(entry, "image_link");
            var productUrl = GetGoogleElement(entry, "link");
            var brand = GetGoogleElement(entry, "brand");
            var category = GetGoogleElement(entry, "google_product_category");
            var availability = GetGoogleElement(entry, "availability");
            var condition = GetGoogleElement(entry, "condition");
            var itemGroupId = GetGoogleElement(entry, "item_group_id");

            // Fiyat parse
            var (price, currency) = ParsePrice(GetGoogleElement(entry, "price"));
            var (salePrice, _) = ParsePrice(GetGoogleElement(entry, "sale_price"));

            // Variant attributes (Renk, Beden)
            var (color, size) = ParseVariantAttributes(entry);

            // Additional images
            var additionalImages = entry.Elements()
                .Where(e => e.Name.LocalName == "additional_image_link")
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
                AdditionalImages: additionalImages.Count > 0 ? additionalImages : null,
                ContentHash: ComputeHash(entry.ToString())
            );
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

        private static Product CreateProductFromFeed(XmlProductDto dto, Guid? integrationId)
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
                AdditionalImages = dto.AdditionalImages != null
                    ? JsonSerializer.Serialize(dto.AdditionalImages)
                    : null,
                ContentHash = dto.ContentHash,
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
            existing.AdditionalImages = dto.AdditionalImages != null
                ? JsonSerializer.Serialize(dto.AdditionalImages)
                : null;
            existing.ContentHash = dto.ContentHash;
            existing.LastSyncedAt = DateTime.UtcNow;
            existing.UpdatedDate = DateTime.UtcNow;
        }

        /// <summary>
        /// ProductCode + Brand kombinasyonundan unique key oluşturur.
        /// </summary>
        private static string GetProductKey(string productCode, string? brand)
        {
            return $"{productCode}|{brand ?? ""}".ToUpperInvariant();
        }

        private static string ComputeHash(string content)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
            return Convert.ToHexString(bytes);
        }
    }
}
