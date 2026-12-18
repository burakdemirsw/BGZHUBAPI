using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.SizeAdvice;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <summary>
/// Bir AI cevabının ürün durumu: ürünleri okunan mağaza (widget; Sosyal Medya AI Asistanı'nda ayarlarından kurulur, kaydedilmez)
/// ve bu cevapta siteden okunan ürünler (aynı ürün bir cevapta iki kez okunmaz).
/// </summary>
public interface IStorefrontProductTurn
{
    StorefrontWidget Widget { get; }
    Dictionary<string, StorefrontCatalogProductModel?> Products { get; }
}

/// <summary>
/// AI asistanlarının ortak ürün araçları: ürün arama, ürün ayrıntısı (canlı fiyat / stok / açıklama), benzer ürün, mağazanın
/// kombini, beden önerisi ve fotoğrafa benzeyen ürünler. Web Sitesi AI Asistanı ile Sosyal Medya AI Asistanı aynı araçları kullanır;
/// ürünün nasıl gösterileceği (sitede kart, Instagram'da görselli kart) asistanındır. Fiyat ve stok her zaman siteden canlı okunur.
/// </summary>
public sealed class StorefrontProductToolkit(
    IStorefrontProductService productService,
    IStorefrontImageSearchService imageSearchService,
    IStorefrontSimilarProductService similarProductService,
    IStorefrontCombinationService combinationService,
    IStorefrontSizeAdviceService sizeAdviceService,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontProductToolkit> logger)
{
    public const string SearchProductsTool = "search_products";
    public const string GetProductDetailsTool = "get_product_details";
    public const string ShowProductsTool = "show_products";
    public const string FindSimilarProductsTool = "find_similar_products";
    /// <summary>Fotoğrafla aramada bu benzerliğin (yüzde) üstündeki ürün büyük olasılıkla fotoğraftaki üründür.</summary>
    public const int ProbableMatchPercent = 93;
    private const int MaxVariantsInToolOutput = 50;
    private const int LowStockThreshold = 3;

    private readonly StorefrontChatOptions _options = options.Value;

    /// <summary>Arama, ayrıntı, gösterme ve benzer ürün araçları. showDescription ürünün müşteriye nasıl gösterildiğini anlatır.</summary>
    public List<OpenAiTool> BuildTools(string showDescription) =>
    [
        new()
        {
            Name = SearchProductsTool,
            Description = "Sitedeki ürünleri ada, markaya, kategoriye, renk / beden adına, stok koduna, barkoda, sitedeki ürün numarasına ya da ürün linkine göre arar. Fiyat yaklaşık 'en düşük' fiyattır; kesin fiyat için kart göster ya da ayrıntı al.",
            Parameters = new OpenAiFunctionParameters
            {
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["query"] = new() { Type = "string", Description = "Aranacak kelimeler (örn. \"siyah elbise\", \"deri ceket\") ya da ürün linki, ürün numarası, stok kodu, barkod." },
                },
                Required = ["query"],
            },
        },
        new()
        {
            Name = GetProductDetailsTool,
            Description = "Bir ürünün canlı fiyatını, beden / renk seçeneklerini, stok durumunu ve mağazanın yazdığı ürün açıklamasını (kumaş, kalıp, ölçü, bakım vb.) getirir.",
            Parameters = new OpenAiFunctionParameters
            {
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["product_id"] = new() { Type = "string", Description = "search_products sonucundaki product_id." },
                },
                Required = ["product_id"],
            },
        },
        new()
        {
            Name = ShowProductsTool,
            Description = showDescription,
            Parameters = new OpenAiFunctionParameters
            {
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["product_ids"] = new()
                    {
                        Type = "array",
                        Description = "Gösterilecek ürünlerin product_id değerleri, önem sırasıyla.",
                        Items = new OpenAiPropertyDefinition { Type = "string" },
                    },
                },
                Required = ["product_ids"],
            },
        },
        new()
        {
            Name = FindSimilarProductsTool,
            Description = "Bir ürüne en çok benzeyen, stoktaki diğer ürünleri en uygunu önce getirir (benzer model, renk, desen). Beden verilirse yalnız o bedeni stokta olanlar gelir; in_stock_options stoktaki seçenekleridir.",
            Parameters = new OpenAiFunctionParameters
            {
                Properties = new Dictionary<string, OpenAiPropertyDefinition>
                {
                    ["product_id"] = new() { Type = "string", Description = "Benzerleri istenen ürünün product_id değeri." },
                    ["size"] = new() { Type = "string", Description = "Müşterinin istediği beden (örn. \"S\", \"38\"). Sohbette yazmadıysa verme." },
                    ["color"] = new() { Type = "string", Description = "Müşterinin istediği renk, ek almadan (örn. \"kırmızı\"). Sohbette yazmadıysa verme." },
                },
                Required = ["product_id"],
            },
        },
    ];

    public async Task<string> SearchAsync(string? query, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
            return StorefrontToolJson.Serialize(new { error = "query boş olamaz." });

        var hits = await productService.SearchAsync(turn.Widget, query, _options.SearchResultLimit, cancellationToken);
        if (hits.Count == 0)
            return StorefrontToolJson.Serialize(new { results = Array.Empty<object>(), note = "Sonuç yok. Daha genel ya da farklı bir kelimeyle dene." });

        return StorefrontToolJson.Serialize(new { results = hits.Select(ToToolResult) });
    }

    public async Task<string> FindSimilarAsync(JsonElement args, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        var productId = StorefrontToolJson.GetString(args, "product_id");
        if (string.IsNullOrWhiteSpace(productId))
            return StorefrontToolJson.Serialize(new { error = "product_id boş olamaz." });

        var query = new StorefrontSimilarProductQuery(productId, StorefrontToolJson.GetString(args, "size"), StorefrontToolJson.GetString(args, "color"));
        var items = await similarProductService.FindAsync(turn.Widget, query, cancellationToken);
        if (items.Count == 0)
        {
            return StorefrontToolJson.Serialize(new
            {
                results = Array.Empty<object>(),
                note = string.IsNullOrWhiteSpace(query.Size)
                    ? "Benzer ürün bulunamadı."
                    : $"{query.Size} bedeni stokta olan benzer ürün bulunamadı; müşteriye bunu söyle.",
            });
        }

        // Ürünler siteden yeni okundu; gösterilirken yeniden okunmaz.
        foreach (var item in items)
            turn.Products[item.Product.ExternalProductId] = item.Product;

        return StorefrontToolJson.Serialize(new
        {
            results = items.Select(i => new
            {
                product_id = i.Product.ExternalProductId,
                name = i.Product.Name,
                brand = i.Product.Brand,
                category = i.Product.Category,
                price_from = i.Variants.Min(v => v.Price),
                currency = i.Variants[0].CurrencyCode,
                in_stock_options = i.Variants.Take(MaxVariantsInToolOutput).Select(v => v.Label),
                color_matches = i.MatchesColor,
            }),
        });
    }

    /// <summary>Mağazanın tanımladığı kombin; tanımsız ürünle parçaları tükenmiş kombin modele ayrı yazılır.</summary>
    public async Task<string> GetCombinationAsync(string? productId, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(productId))
            return StorefrontToolJson.Serialize(new { error = "product_id boş olamaz." });

        var combination = await combinationService.FindAsync(turn.Widget, productId, cancellationToken);
        if (combination.Products.Count == 0)
        {
            return StorefrontToolJson.Serialize(new
            {
                results = Array.Empty<object>(),
                note = combination.IsDefined ? "Kombindeki ürünlerin hepsi tükenmiş." : "Mağaza bu ürün için kombin tanımlamamış.",
            });
        }

        // Ürünler siteden yeni okundu; gösterilirken yeniden okunmaz.
        foreach (var product in combination.Products)
            turn.Products[product.ExternalProductId] = product;

        return StorefrontToolJson.Serialize(new
        {
            results = combination.Products.Select(p =>
            {
                var variants = p.ActiveVariants.Where(v => v.IsAvailable).ToList();
                return new
                {
                    product_id = p.ExternalProductId,
                    name = p.Name,
                    brand = p.Brand,
                    category = p.Category,
                    price_from = variants.Min(v => v.Price),
                    currency = variants[0].CurrencyCode,
                    in_stock_options = variants.Take(MaxVariantsInToolOutput).Select(v => v.Label),
                };
            }),
        });
    }

    /// <summary>Arama sonucunun modele verilen alanları.</summary>
    private static object ToToolResult(StorefrontCatalogSearchHit hit) => new
    {
        product_id = hit.ProductId,
        name = hit.Name,
        brand = hit.Brand,
        category = hit.Category,
        price_from = hit.MinPrice,
        currency = hit.CurrencyCode,
        in_stock = hit.IsInStock,
    };

    /// <summary>
    /// Fotoğrafa benzeyen ürünlerin modele verilen notu (müşterinin mesajının sonuna eklenir). Arama hata verirse cevap yine
    /// üretilir.
    /// </summary>
    public async Task<string> DescribePhotoMatchesAsync(byte[] jpeg, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        IReadOnlyList<StorefrontImageSearchHit> hits;
        try
        {
            hits = await imageSearchService.SearchByPhotoAsync(turn.Widget, jpeg, _options.SearchResultLimit, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Fotoğrafla ürün arama başarısız. Company={CompanyId}", turn.Widget.CompanyId);
            return "\n[fotoğrafa benzeyen ürünler şu anda aranamıyor]";
        }

        if (hits.Count == 0)
            return "\n[mağazada fotoğrafa benzeyen ürün bulunamadı]";

        var matches = hits.Select(h =>
            $"{h.Product.Name} (product_id: {h.Product.ProductId}, benzerlik: %{(int)Math.Round(h.Similarity * 100)}, {(h.Product.IsInStock ? "stokta" : "stokta yok")})");
        return $"\n[mağazada fotoğrafa en çok benzeyen ürünler: {string.Join("; ", matches)}]";
    }

    public async Task<string> GetDetailsAsync(string? productId, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        var product = string.IsNullOrWhiteSpace(productId) ? null : await GetLiveProductAsync(productId, turn, cancellationToken);
        if (product is null || !product.IsActive)
            return StorefrontToolJson.Serialize(new { error = "Ürün bulunamadı ya da satışta değil." });

        return StorefrontToolJson.Serialize(new
        {
            product_id = product.ExternalProductId,
            name = product.Name,
            brand = product.Brand,
            category = product.Category,
            in_stock = product.IsInStock,
            description = StorefrontHtmlText.ToPlainText(product.DescriptionHtml, _options.MaxProductDescriptionLength),
            variants = product.ActiveVariants.Where(v => v.Price > 0).Take(MaxVariantsInToolOutput).Select(v => new
            {
                variant_id = v.ExternalVariantId,
                label = v.Label,
                price = v.Price,
                list_price = v.ListPrice,
                currency = v.CurrencyCode,
                in_stock = v.IsAvailable,
                low_stock = v.IsAvailable && !v.SellsWithoutStock && v.StockQuantity <= LowStockThreshold,
            }),
        });
    }

    /// <summary>
    /// Gösterilecek ürünler, canlı okunmuş ve satışta olanlar: en çok max kadar, zaten gösterilenler (isShown) atlanır.
    /// Satışta olmayanlar notAvailable'a yazılır.
    /// </summary>
    public async Task<(List<StorefrontCatalogProductModel> Products, List<string> NotAvailable)> PickProductsAsync(
        IReadOnlyList<string> productIds, int max, Func<string, bool> isShown, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        var products = new List<StorefrontCatalogProductModel>();
        var notAvailable = new List<string>();
        foreach (var productId in productIds.Distinct())
        {
            if (products.Count >= max)
                break;
            if (isShown(productId))
                continue;

            var product = await GetLiveProductAsync(productId, turn, cancellationToken);
            if (product is { IsActive: true })
                products.Add(product);
            else
                notAvailable.Add(productId);
        }
        return (products, notAvailable);
    }

    /// <summary>Mağaza "Bedenimi Bul"u açmış; sitedeki sohbette beden önerme aracı verilir.</summary>
    public bool CanAdviseSize(StorefrontWidget widget) => sizeAdviceService.IsEnabled(widget);

    /// <summary>
    /// Bedeni sunucu hesaplar. Ürün bulunamazsa ya da girilen ölçü geçersizse Error doludur; boy / kilo eksikse Advice'ın durumu
    /// "needs_input"tır (sitede form kartı, sosyal medyada soru).
    /// </summary>
    public async Task<(StorefrontCatalogProductModel? Product, StorefrontSizeAdvice? Advice, string? Error)> AdviseSizeAsync(
        JsonElement args, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        var productId = StorefrontToolJson.GetString(args, "product_id");
        var product = string.IsNullOrWhiteSpace(productId) ? null : await GetLiveProductAsync(productId, turn, cancellationToken);
        if (product is not { IsActive: true })
            return (null, null, StorefrontToolJson.Serialize(new { error = "Ürün bulunamadı ya da satışta değil." }));

        try
        {
            var advice = await sizeAdviceService.AdviseAsync(turn.Widget, product, StorefrontSizeAdviceTool.ReadInput(args), cancellationToken);
            return (product, advice, null);
        }
        catch (AppException ex)
        {
            return (product, null, StorefrontToolJson.Serialize(new { error = ex.Message }));
        }
    }

    /// <summary>Beden önerisinin modele verilen sonucu; nedenler ve seçenekler sonuç kartından okunur.</summary>
    public static string DescribeSizeAdvice(StorefrontCatalogProductModel product, StorefrontSizeAdvice advice)
    {
        var result = advice.Card as StorefrontSizeResultCard;
        return StorefrontToolJson.Serialize(new
        {
            status = advice.Status,
            product = product.Name,
            summary = advice.Summary,
            size = result?.Size,
            confidence = result?.Confidence,
            in_stock = result?.IsInStock,
            reasons = result?.Reasons,
            alternative_size = result?.AlternativeSize,
            alternative_note = result?.AlternativeNote,
        });
    }

    /// <summary>Aynı cevapta aynı ürün iki kez okunmaz.</summary>
    public async Task<StorefrontCatalogProductModel?> GetLiveProductAsync(string productId, IStorefrontProductTurn turn, CancellationToken cancellationToken)
    {
        var key = productId.Trim();
        if (turn.Products.TryGetValue(key, out var cached))
            return cached;

        var product = await productService.GetProductAsync(turn.Widget, key, cancellationToken);
        turn.Products[key] = product;
        return product;
    }
}

/// <summary>Asistan araçlarının JSON yardımcıları: argüman okuma ve araç çıktısı yazma.</summary>
public static class StorefrontToolJson
{
    /// <summary>Türkçe harfler \u kaçışıyla yazılmaz: uzun ürün açıklaması gereksiz token harcamasın.</summary>
    private static readonly JsonSerializerOptions ToolJson = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(object value) => JsonSerializer.Serialize(value, ToolJson);

    public static bool IsTrue(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    public static string? GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    public static IReadOnlyList<string> ReadStringArray(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
            return [];
        if (value.ValueKind == JsonValueKind.String)
            return string.IsNullOrWhiteSpace(value.GetString()) ? [] : [value.GetString()!.Trim()];
        if (value.ValueKind != JsonValueKind.Array)
            return [];

        return value.EnumerateArray()
            .Select(v => v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null,
            })
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim())
            .ToList();
    }
}
