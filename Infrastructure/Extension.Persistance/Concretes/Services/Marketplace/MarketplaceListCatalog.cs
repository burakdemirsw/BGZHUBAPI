using System;
using System.Collections.Generic;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>Sağlayıcının sayfayı nasıl istediği.</summary>
internal enum MarketplacePagingMode
{
    /// <summary>Tek çağrıda bütün kayıtlar döner.</summary>
    None = 0,

    /// <summary>Sayfa numarası (<see cref="MarketplacePaging.FirstPage"/>'den başlar).</summary>
    Page = 1,

    /// <summary>Atlanacak kayıt sayısı.</summary>
    Offset = 2,

    /// <summary>Önceki yanıttaki imleç (endCursor).</summary>
    Cursor = 3
}

/// <param name="PositionArgument">Sayfa / atlama / imleç parametresi.</param>
/// <param name="SizeArgument">Sayfa boyutu parametresi; tool desteklemiyorsa null.</param>
/// <param name="Size">İstenecek sayfa boyutu: sağlayıcının kabul ettiği en büyük değer.</param>
internal sealed record MarketplacePaging(
    MarketplacePagingMode Mode,
    string? PositionArgument = null,
    string? SizeArgument = null,
    int? Size = null,
    int FirstPage = 0)
{
    public static readonly MarketplacePaging None = new(MarketplacePagingMode.None);

    public static MarketplacePaging ByPage(string? sizeArgument, int? size, int firstPage = 0)
        => new(MarketplacePagingMode.Page, "page", sizeArgument, size, firstPage);

    public static MarketplacePaging ByOffset(int size) => new(MarketplacePagingMode.Offset, "offset", "limit", size);

    public static MarketplacePaging ByCursor(int size) => new(MarketplacePagingMode.Cursor, "after", "limit", size);
}

/// <param name="ExtraFlags">Dışa aktarmada true gönderilen ek argümanlar (ör. sipariş satırları); modele sunulmaz.</param>
internal sealed record MarketplaceListDefinition(
    string Title,
    MarketplaceListKind Kind,
    MarketplacePaging Paging,
    IReadOnlyList<string>? ExtraFlags = null);

/// <summary>
/// Bütün sayfalarıyla okunabilen listeleme tool'ları. Yeni bir listeleme tool'u eklendiğinde buraya da yazılır; burada
/// olmayan tool'un listesi dışa aktarılamaz. Yalnız okuma tool'ları yazılır: katalogdaki tool yeniden çalıştırılır.
/// </summary>
internal static class MarketplaceListCatalog
{
    // Sipariş tarihine göre Trendyol listesi her çağrıda paketleri yeniden tarar; bütün kayıtlar tek sayfada istenir.
    private const int TrendyolOrderExportSize = MarketplaceListReader.MaxRecords;

    // İkas'ın kabul ettiği en büyük sayfa: istek sayısı sınırlıdır (bkz. Website/RateLimit).
    private const int IkasPageSize = 200;

    // Tarihe göre ürün listesi her sayfada kataloğu baştan tarar; bütün kayıtlar tek sayfada istenir.
    private const int IkasProductsByDateExportSize = MarketplaceListReader.MaxRecords;

    private static readonly Dictionary<string, MarketplaceListDefinition> Definitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["trendyol_get_orders"] = Orders("Trendyol", MarketplacePaging.ByPage("size", TrendyolOrderExportSize)),
        ["trendyol_get_orders_by_date"] = Orders("Trendyol", MarketplacePaging.ByPage("size", TrendyolOrderExportSize)),
        ["trendyol_get_products_inventory"] = new("Trendyol Stok ve Fiyatları", MarketplaceListKind.Products, MarketplacePaging.ByPage("size", 100)),
        ["trendyol_get_products"] = Products("Trendyol", MarketplacePaging.ByPage("size", 100)),
        ["trendyol_get_customer_questions"] = Questions("Trendyol", MarketplacePaging.ByPage("size", 50)),
        ["trendyol_get_claims"] = Claims("Trendyol", MarketplacePaging.ByPage("size", 50)),
        ["trendyol_get_customers"] = Customers("Trendyol", MarketplacePaging.None),

        ["hepsiburada_get_order_list"] = Orders("Hepsiburada", MarketplacePaging.ByOffset(100)),
        ["hepsiburada_get_customer_questions"] = Questions("Hepsiburada", MarketplacePaging.ByPage("size", 100, firstPage: 1)),
        ["hepsiburada_get_products"] = Products("Hepsiburada", MarketplacePaging.ByPage("size", 100)),
        ["hepsiburada_get_ordered_products"] = new("Hepsiburada Satılan Ürünler", MarketplaceListKind.Products, MarketplacePaging.ByPage("size", 100)),
        ["hepsiburada_get_listings"] = new("Hepsiburada Stok ve Fiyatları", MarketplaceListKind.Products, MarketplacePaging.ByOffset(100)),
        ["hepsiburada_get_product_stock"] = new("Hepsiburada Stokları", MarketplaceListKind.Products, MarketplacePaging.None),
        ["hepsiburada_get_customers"] = Customers("Hepsiburada", MarketplacePaging.None),

        ["n11_get_orders"] = Orders("N11", MarketplacePaging.ByPage("size", 100)),
        ["n11_get_products"] = Products("N11", MarketplacePaging.ByPage("size", 250)),
        ["n11_get_customer_questions"] = Questions("N11", MarketplacePaging.ByPage("size", 100)),
        ["n11_get_claims"] = Claims("N11", MarketplacePaging.ByPage(sizeArgument: null, size: null)),

        ["ciceksepeti_get_orders"] = Orders("Çiçeksepeti", MarketplacePaging.ByPage("pageSize", 100)),
        ["ciceksepeti_get_products"] = Products("Çiçeksepeti", MarketplacePaging.ByPage("pageSize", 60, firstPage: 1)),
        ["ciceksepeti_get_claims"] = Claims("Çiçeksepeti", MarketplacePaging.ByPage("pageSize", 100)),
        ["ciceksepeti_get_customer_questions"] = Questions("Çiçeksepeti", MarketplacePaging.ByPage(sizeArgument: null, size: null, firstPage: 1)),

        ["beymen_get_orders"] = Orders("Beymen", MarketplacePaging.ByPage("size", 100)),
        ["beymen_get_customer_questions"] = Questions("Beymen", MarketplacePaging.ByPage("size", 100)),
        ["beymen_get_products"] = Products("Beymen", MarketplacePaging.ByPage("size", 100)),
        ["beymen_get_ordered_products"] = new("Beymen Satılan Ürünler", MarketplaceListKind.Products, MarketplacePaging.ByPage(sizeArgument: null, size: null)),
        ["beymen_get_customers"] = Customers("Beymen", MarketplacePaging.None),

        ["boyner_get_orders"] = Orders("Boyner", MarketplacePaging.ByPage("size", 50)),
        ["boyner_get_products"] = Products("Boyner", MarketplacePaging.ByPage("size", 200)),
        ["boyner_get_products_by_date"] = Products("Boyner", MarketplacePaging.ByPage("size", 100)),
        ["boyner_get_product_stock"] = new("Boyner Stokları", MarketplaceListKind.Products, MarketplacePaging.None),
        ["boyner_get_customers"] = Customers("Boyner", MarketplacePaging.None),

        ["modanisa_get_orders"] = Orders("Modanisa", MarketplacePaging.ByPage("size", 100, firstPage: 1)),
        ["modanisa_get_products"] = Products("Modanisa", MarketplacePaging.ByPage("size", 50, firstPage: 1)),

        ["idefix_get_orders"] = Orders("İdefix", MarketplacePaging.ByPage("limit", 50, firstPage: 1)),
        ["idefix_get_claims"] = Claims("İdefix", MarketplacePaging.ByPage("limit", 50, firstPage: 1)),
        ["idefix_get_products"] = Products("İdefix", MarketplacePaging.ByPage("limit", 50, firstPage: 1)),
        ["idefix_get_customer_questions"] = Questions("İdefix", MarketplacePaging.ByPage("limit", 50, firstPage: 1)),
        ["idefix_get_order_questions"] = new("İdefix Sipariş Soruları", MarketplaceListKind.Questions, MarketplacePaging.ByPage("limit", 50, firstPage: 1)),

        // Sohbet listesi sipariş satırlarını taşımaz; dışa aktarmada satırlar da istenir.
        ["ticimax_get_orders"] = Orders("Ticimax", MarketplacePaging.ByPage("pageSize", 100, firstPage: 1)) with
        {
            ExtraFlags = [MarketplaceToolRouter.TicimaxIncludeItemsArgument]
        },
        ["ticimax_get_products"] = Products("Ticimax", MarketplacePaging.ByPage("pageSize", 100, firstPage: 1)),
        ["ticimax_get_products_by_date"] = Products("Ticimax", MarketplacePaging.ByPage("pageSize", 100, firstPage: 1)),
        ["ticimax_get_stocks"] = new("Ticimax Stokları", MarketplaceListKind.Products, MarketplacePaging.None),
        ["ticimax_get_customers"] = Customers("Ticimax", MarketplacePaging.ByPage("pageSize", 100, firstPage: 1)),
        ["ticimax_get_refund_payments"] = new("Ticimax Para İadeleri", MarketplaceListKind.Other, MarketplacePaging.None),
        ["ticimax_get_failed_payments"] = new("Ticimax Hatalı Ödemeler", MarketplaceListKind.Other, MarketplacePaging.ByPage("pageSize", 100, firstPage: 1)),
        ["ticimax_get_product_reviews"] = new("Ticimax Ürün Yorumları", MarketplaceListKind.Other, MarketplacePaging.None),

        ["ikas_get_orders"] = Orders("ikas", MarketplacePaging.ByPage("limit", IkasPageSize, firstPage: 1)),
        ["ikas_get_products"] = Products("ikas", MarketplacePaging.ByPage("limit", IkasPageSize, firstPage: 1)),
        ["ikas_get_products_by_date"] = Products("ikas", MarketplacePaging.ByPage("limit", IkasProductsByDateExportSize, firstPage: 1)),
        ["ikas_get_stocks"] = new("ikas Stokları", MarketplaceListKind.Products, MarketplacePaging.None with { SizeArgument = "limit", Size = 200 }),
        ["ikas_get_customers"] = Customers("ikas", MarketplacePaging.ByPage("limit", 100, firstPage: 1)),

        ["shopify_get_order_list"] = Orders("Shopify", MarketplacePaging.ByCursor(10)),
        ["shopify_get_products"] = Products("Shopify", MarketplacePaging.ByCursor(25)),
        ["shopify_get_products_by_date"] = Products("Shopify", MarketplacePaging.ByCursor(5)),
        ["shopify_get_stock"] = new("Shopify Stokları", MarketplaceListKind.Products, MarketplacePaging.None with { SizeArgument = "limit", Size = 50 }),
        ["shopify_get_customers"] = Customers("Shopify", MarketplacePaging.ByCursor(50)),

        ["ideasoft_get_orders"] = Orders("Ideasoft", MarketplacePaging.ByPage("limit", 100, firstPage: 1)),
        ["ideasoft_get_customers"] = Customers("Ideasoft", MarketplacePaging.ByPage("limit", 50, firstPage: 1))
    };

    public static MarketplaceListDefinition? Find(string? toolName)
        => string.IsNullOrWhiteSpace(toolName) ? null : Definitions.GetValueOrDefault(toolName.Trim());

    private static MarketplaceListDefinition Orders(string provider, MarketplacePaging paging)
        => new($"{provider} Siparişleri", MarketplaceListKind.Orders, paging);

    private static MarketplaceListDefinition Products(string provider, MarketplacePaging paging)
        => new($"{provider} Ürünleri", MarketplaceListKind.Products, paging);

    private static MarketplaceListDefinition Claims(string provider, MarketplacePaging paging)
        => new($"{provider} İadeleri", MarketplaceListKind.Claims, paging);

    private static MarketplaceListDefinition Questions(string provider, MarketplacePaging paging)
        => new($"{provider} Soruları", MarketplaceListKind.Questions, paging);

    private static MarketplaceListDefinition Customers(string provider, MarketplacePaging paging)
        => new($"{provider} Müşterileri", MarketplaceListKind.Customers, paging);
}
