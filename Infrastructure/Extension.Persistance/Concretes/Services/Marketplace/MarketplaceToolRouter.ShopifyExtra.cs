using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Shopify ek tool'ları: sipariş listesi, ürün arama, tarihe göre ürün, stok ve müşteri.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string ShopifyCredentialHint = "Gerekli ayarlar: shop, access_token, api_version.";
    private const string ShopifyGetOrderListTool = "shopify_get_order_list";
    private const string ShopifyGetProductsTool = "shopify_get_products";
    private const string ShopifyGetProductsByDateTool = "shopify_get_products_by_date";
    private const string ShopifyGetStockTool = "shopify_get_stock";
    private const string ShopifyGetCustomersTool = "shopify_get_customers";

    // ShopifyService okuma hatasını loglayıp null döner; "kayıt yok" sanılmasın diye hata olarak iletilir.
    private const string ShopifyNoResponseMessage =
        "Shopify'dan yanıt alınamadı. Bağlantı bilgileri ya da uygulamanın okuma yetkisi (scope) eksik olabilir; bu, kayıt olmadığı anlamına gelmez.";

    private sealed record ShopifyProductsByDateArgs(
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        string? DateField = null,
        int Limit = 5,
        string? After = null);

    private ProviderToolSet CreateShopifyToolSet() =>
        new("shopify",
        [
            BuildTool(ShopifyGetOrderListTool,
                "Shopify siparişlerini tarih, ödeme ve gönderi durumuna göre listeler (en yeni önce): sipariş adı (#1001), tarih, ödeme / gönderi "
                + "durumu, tutar, müşteri, ürünler. \"Bugün gelen siparişler\", \"kargolanmamış siparişler\", \"#1001 numaralı sipariş\" gibi "
                + "sorularda kullan; tek siparişin tüm detayı için dönen id ile shopify_get_orders çağır. hasNextPage=true ise endCursor'ı "
                + "after alanına vererek devam et. 60 günden eski siparişler mağaza yetkisine bağlı olarak dönmeyebilir.",
                ShopifyCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Oluşturulma tarihi başlangıcı (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Oluşturulma tarihi bitişi (opsiyonel); yalnız gün verilirse o gün dahil." },
                    ["financialStatus"] = new() { Type = "string", Enum = ["paid", "pending", "authorized", "refunded", "partially_refunded", "voided"], Description = "Ödeme durumu (opsiyonel)." },
                    ["fulfillmentStatus"] = new() { Type = "string", Enum = ["unshipped", "shipped", "partial", "unfulfilled", "fulfilled"], Description = "Gönderi durumu (opsiyonel)." },
                    ["search"] = new() { Type = "string", Description = "Shopify arama söz dizimi (opsiyonel), örn. name:#1001, email:ali@ornek.com, tag:vip." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan ve en fazla 10." },
                    ["after"] = new() { Type = "string", Description = "Sonraki sayfa için önceki yanıttaki endCursor." }
                }),
            BuildTool(ShopifyGetProductsTool,
                "Shopify ürünlerini arar / listeler (son güncellenen önce): ad, durum, marka, tip, toplam stok, fiyat aralığı ve ilk 10 varyantın "
                + "SKU, barkod, fiyat, stok bilgisi. hasNextPage=true ise endCursor'ı after alanına vererek devam et.",
                ShopifyCredentialHint,
                new()
                {
                    ["search"] = new() { Type = "string", Description = "Serbest metin ya da Shopify arama söz dizimi (opsiyonel), örn. title:tişört, vendor:Marka, status:active." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 10, en fazla 25." },
                    ["after"] = new() { Type = "string", Description = "Sonraki sayfa için önceki yanıttaki endCursor." }
                }),
            BuildTool(ShopifyGetProductsByDateTool,
                "Shopify'da tarih aralığında güncellenen veya oluşturulan ürünleri varyantlarıyla listeler. \"Bu hafta eklenen ürünler\" gibi "
                + "sorularda kullan. startDate veya endDate'ten en az biri zorunludur; hasNextPage=true ise endCursor'ı after alanına ver.",
                ShopifyCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi; yalnız gün verilirse o gün dahil." },
                    ["dateField"] = new() { Type = "string", Enum = ["updated", "created"], Description = "Hangi tarih: updated (güncellenme, varsayılan) veya created (oluşturulma)." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan ve en fazla 5." },
                    ["after"] = new() { Type = "string", Description = "Sonraki sayfa için önceki yanıttaki endCursor." }
                }),
            BuildTool(ShopifyGetStockTool,
                "Shopify'da barkod veya ürün koduna (SKU) göre stoğu lokasyon bazında çeker: satılabilir (available), fiziksel (onHand), siparişe "
                + "ayrılmış (committed), yolda (incoming). Shopify stok sorularında öncelikle bunu kullan. Tam SKU bulunamazsa kod model kodu "
                + "sayılır ve o kodla başlayan varyantlar döner. barcode veya productCode'dan biri zorunludur.",
                ShopifyCredentialHint,
                new()
                {
                    ["barcode"] = new() { Type = "string", Description = "Varyant barkodu." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün / stok kodu (SKU) ya da model kodu." },
                    ["limit"] = new() { Type = "integer", Description = "En fazla varyant sayısı. Varsayılan ve en fazla 50." }
                }),
            BuildTool(ShopifyGetCustomersTool,
                "Shopify müşterilerini arar / listeler: ad, e-posta, telefon, sipariş adedi, toplam harcama, son sipariş, etiketler. "
                + "\"Ayşe Yılmaz ne kadar harcamış\" gibi sorularda kullan. hasNextPage=true ise endCursor'ı after alanına ver.",
                ShopifyCredentialHint,
                new()
                {
                    ["customerId"] = new() { Type = "string", Description = "Shopify müşteri ID'si (opsiyonel)." },
                    ["email"] = new() { Type = "string", Description = "E-posta (opsiyonel)." },
                    ["phone"] = new() { Type = "string", Description = "Telefon (opsiyonel)." },
                    ["firstName"] = new() { Type = "string", Description = "Ad (opsiyonel)." },
                    ["lastName"] = new() { Type = "string", Description = "Soyad (opsiyonel)." },
                    ["search"] = new() { Type = "string", Description = "Ad, e-posta, telefon üzerinde serbest arama (opsiyonel)." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 10, en fazla 50." },
                    ["after"] = new() { Type = "string", Description = "Sonraki sayfa için önceki yanıttaki endCursor." }
                })
        ],
        ExecuteShopifyExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteShopifyExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "shopify";

        if (toolName.Equals(ShopifyGetOrderListTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ShopifyOrderListQuery>(payload) ?? new ShopifyOrderListQuery();
            query = query with { EndDate = ExtraInclusiveEnd(query.EndDate), Limit = ExtraClampPageSize(query.Limit, 10, 10) };
            return ExecuteTypedAsync(provider, ShopifyGetOrderListTool,
                async () =>
                {
                    var page = await _shopifyService.GetOrderListAsync(companyId, query, cancellationToken)
                        ?? throw new InvalidOperationException(ShopifyNoResponseMessage);
                    return new
                    {
                        hasNextPage = page.HasNextPage,
                        endCursor = page.EndCursor,
                        orders = page.Orders.Select(CompactShopifyOrder).ToList()
                    };
                },
                r => r.orders.Count);
        }

        if (toolName.Equals(ShopifyGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ShopifyProductQuery>(payload) ?? new ShopifyProductQuery();
            query = query with { Limit = ExtraClampPageSize(query.Limit, 10, 25) };
            return ExecuteTypedAsync(provider, ShopifyGetProductsTool,
                async () => CompactShopifyProducts(await _shopifyService.GetProductsAsync(companyId, query, cancellationToken)),
                r => r.Products.Count);
        }

        if (toolName.Equals(ShopifyGetProductsByDateTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<ShopifyProductsByDateArgs>(payload) ?? new ShopifyProductsByDateArgs();
            var query = new ShopifyProductDateRangeQuery(
                args.StartDate,
                ExtraInclusiveEnd(args.EndDate),
                string.Equals(args.DateField?.Trim(), "created", StringComparison.OrdinalIgnoreCase)
                    ? ShopifyProductDateField.Created
                    : ShopifyProductDateField.Updated,
                ExtraClampPageSize(args.Limit, 5, 5),
                args.After);

            return ExecuteTypedAsync(provider, ShopifyGetProductsByDateTool,
                async () => CompactShopifyProducts(await _shopifyService.GetProductsByDateRangeAsync(companyId, query, cancellationToken)),
                r => r.Products.Count);
        }

        if (toolName.Equals(ShopifyGetStockTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ShopifyStockQuery>(payload) ?? new ShopifyStockQuery();
            query = query with { Limit = ExtraClampPageSize(query.Limit, 50, 50) };
            return ExecuteTypedAsync(provider, ShopifyGetStockTool,
                async () => await _shopifyService.GetStockAsync(companyId, query, cancellationToken)
                    ?? throw new InvalidOperationException(ShopifyNoResponseMessage),
                r => r.Count);
        }

        if (toolName.Equals(ShopifyGetCustomersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ShopifyCustomerQuery>(payload) ?? new ShopifyCustomerQuery();
            query = query with { Limit = ExtraClampPageSize(query.Limit, 10, 50) };
            return ExecuteTypedAsync(provider, ShopifyGetCustomersTool,
                async () =>
                {
                    var page = await _shopifyService.GetCustomersAsync(companyId, query, cancellationToken)
                        ?? throw new InvalidOperationException(ShopifyNoResponseMessage);
                    return new
                    {
                        hasNextPage = page.HasNextPage,
                        endCursor = page.EndCursor,
                        customers = page.Customers.Select(customer => new
                        {
                            customerId = customer.Id,
                            fullName = customer.DisplayName,
                            email = customer.DefaultEmailAddress?.EmailAddress,
                            phone = customer.DefaultPhoneNumber?.PhoneNumber,
                            orderCount = customer.NumberOfOrders,
                            totalSpent = customer.AmountSpent?.Amount,
                            currency = customer.AmountSpent?.CurrencyCode,
                            city = customer.DefaultAddress?.City,
                            createdAt = customer.CreatedAt,
                            lastOrderName = customer.LastOrder?.Name,
                            lastOrderDate = customer.LastOrder?.CreatedAt,
                            tags = customer.Tags,
                            state = customer.State
                        }).ToList()
                    };
                },
                r => r.customers.Count);
        }

        return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen Shopify tool'u."));
    }

    private static object CompactShopifyOrder(ShopifyOrder order) => new
    {
        id = order.Id,
        name = order.Name,
        createdAt = order.CreatedAt,
        cancelledAt = order.CancelledAt,
        financialStatus = order.DisplayFinancialStatus,
        fulfillmentStatus = order.DisplayFulfillmentStatus,
        total = order.TotalPriceSet?.ShopMoney?.Amount,
        currency = order.TotalPriceSet?.ShopMoney?.CurrencyCode ?? order.CurrencyCode,
        customerName = order.Customer?.DisplayName ?? order.ShippingAddress?.Name,
        city = order.ShippingAddress?.City,
        tags = order.Tags,
        // Liste sorgusu sipariş başına ilk 10 satırı getirir.
        items = (order.LineItems?.Edges ?? [])
            .Where(edge => edge.Node is not null)
            .Select(edge => new
            {
                name = edge.Node!.Name ?? edge.Node.Title,
                sku = edge.Node.Sku,
                quantity = edge.Node.Quantity
            })
            .ToList()
    };

    private sealed record ShopifyCompactProductPage(bool HasNextPage, string? EndCursor, List<object> Products);

    private static ShopifyCompactProductPage CompactShopifyProducts(ShopifyProductPage? page)
    {
        if (page is null)
            throw new InvalidOperationException(ShopifyNoResponseMessage);

        return new ShopifyCompactProductPage(page.HasNextPage, page.EndCursor, page.Items.Select(CompactShopifyProduct).ToList());
    }

    private static object CompactShopifyProduct(ShopifyProduct product) => new
    {
        id = product.Id,
        title = product.Title,
        status = product.Status,
        vendor = product.Vendor,
        productType = product.ProductType,
        totalInventory = product.TotalInventory,
        minPrice = product.PriceRange?.MinVariantPrice?.Amount,
        maxPrice = product.PriceRange?.MaxVariantPrice?.Amount,
        currency = product.PriceRange?.MinVariantPrice?.CurrencyCode,
        url = product.OnlineStoreUrl,
        createdAt = product.CreatedAt,
        updatedAt = product.UpdatedAt,
        variants = (product.Variants?.Nodes ?? []).Select(variant => new
        {
            title = variant.Title,
            sku = variant.Sku,
            barcode = variant.Barcode,
            price = variant.Price,
            compareAtPrice = variant.CompareAtPrice,
            stock = variant.InventoryQuantity
        }).ToList()
    };
}
