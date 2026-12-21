using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Shopify ek tool'ları: sipariş listesi, satış özeti, ürün arama, tarihe göre ürün, stok, depolar ve müşteri;
/// stok / fiyat değiştirme, siparişi kargoya verme ve gönderiyi güncelleme (onaylı, <c>MarketplaceToolRouter.Approval.cs</c>).
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string ShopifyCredentialHint = "Gerekli ayarlar: shop, access_token, api_version.";
    private const string ShopifyGetOrderListTool = "shopify_get_order_list";
    private const string ShopifyGetProductsTool = "shopify_get_products";
    private const string ShopifyGetProductsByDateTool = "shopify_get_products_by_date";
    private const string ShopifyGetStockTool = "shopify_get_stock";
    private const string ShopifyGetCustomersTool = "shopify_get_customers";
    private const string ShopifyGetSalesSummaryTool = "shopify_get_sales_summary";
    private const string ShopifyGetStockLocationsTool = "shopify_get_stock_locations";
    private const string ShopifyUpdateStocksTool = "shopify_update_stocks";
    private const string ShopifyUpdatePricesTool = "shopify_update_prices";
    private const string ShopifyFulfillOrderTool = "shopify_fulfill_order";
    private const string ShopifyUpdateFulfillmentTool = "shopify_update_fulfillment";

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
                "Shopify siparişlerini tarih, ödeme ve gönderi durumuna göre listeler (en yeni önce): sipariş numarası (#1001), tarih, ödeme / "
                + "gönderi durumu, tutar, müşteri, ödeme yolu, kargo ve takip numarası, ürünler; totalCount filtreye uyan bütün siparişlerin "
                + "sayısıdır (isCountAtLeast=true ise alt sınır). \"Bugün gelen siparişler\", \"kargolanmamış siparişler\", \"kaç sipariş var\" "
                + "gibi sorularda kullan; tek siparişin adresi, faturası ve indirimleri için shopify_get_orders'ı orderNumber ile çağır. Ciro ya "
                + $"da en çok satanlar için {ShopifyGetSalesSummaryTool} kullan. hasNextPage=true ise endCursor'ı after alanına vererek devam "
                + "et. 60 günden eski siparişler mağaza yetkisine (read_all_orders) bağlı olarak dönmeyebilir.",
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
                }),
            BuildTool(ShopifyGetSalesSummaryTool,
                "Shopify'da verilen tarih aralığının satış özeti: sipariş adedi, brüt ciro, ödemesi alınmış siparişlerin net cirosu (iptal / iade "
                + "hariç; ödemesi bekleyenler ayrı), iadeler düşülmüş ciro, ortalama sepet, kargo ücreti ve vergi toplamı; ödeme ve gönderi "
                + "durumuna, satış kanalına, ödeme yoluna (kapıda ödeme, havale…), kargo yöntemine, indirim koduna ve sipariş etiketine göre "
                + "dağılım; ödemesi alınmış ama kargoya verilmemiş siparişlerin numaraları; en çok satan 10 ürün (adet). \"Bu ay ne kadar sattık\", "
                + "\"en çok satan ürünler\", \"kaç sipariş kapıda ödemeli\", \"hangi indirim kodu ne kadar kullanıldı\", \"kargolanmayı bekleyen "
                + "ödenmiş sipariş var mı\" gibi sorularda kullan. Dönemin bütün siparişleri okunur; dönemi tek çağrıda iste, uzun dönem birkaç "
                + "dakika sürebilir.",
                ShopifyCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (zorunlu, örn. 2026-12-01)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (zorunlu); yalnız gün verilirse o gün dahil." }
                },
                ["startDate", "endDate"]),
            BuildTool(ShopifyGetStockLocationsTool,
                "Shopify'daki depo / mağazaları (ad, şehir, locationId, aktif mi, online siparişleri karşılıyor mu) listeler. Stok güncellerken "
                + "varyant birden çok depoda tutuluyorsa hangisi olduğunu sormak için kullan.",
                ShopifyCredentialHint,
                new()),
            BuildTool(ShopifyUpdateStocksTool,
                $"Shopify'da varyantların stoğunu değiştirir (tek seferde en fazla {ShopifyChatService.MaxChangeItems} varyant). quantity "
                + "eklenecek miktar değil, depodaki yeni satılabilir (available) stoktur. Bu bir yazma işlemidir ve sitedeki satılabilir stoğu "
                + $"değiştirir: önce {ShopifyGetStockTool} ile mevcut stoğu göster; varyant birden çok depoda tutuluyorsa hangisi olduğunu "
                + $"kullanıcıya sor ({ShopifyGetStockLocationsTool}). " + ApprovalFlowRule
                + " Stok okunduktan sonra başka bir satış stoğu değiştirdiyse Shopify isteği reddeder; o zaman stoğu yeniden okuyup kullanıcıya sor.",
                ShopifyCredentialHint,
                new()
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Güncellenecek varyantlar.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new()
                            {
                                ["code"] = new() { Type = "string", Description = "Varyantın barkodu (tercih edilir) ya da ürün kodu (SKU)." },
                                ["quantity"] = new() { Type = "number", Description = "Depodaki yeni satılabilir stok (0 veya üzeri tam sayı)." },
                                ["locationId"] = new() { Type = "string", Description = $"Depo ({ShopifyGetStockLocationsTool}); varyant tek depoda tutuluyorsa boş bırak." }
                            },
                            Required = ["code", "quantity"]
                        }
                    },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["items"]),
            BuildTool(ShopifyUpdatePricesTool,
                $"Shopify'da varyantların satış fiyatını ve / veya üstü çizili fiyatını değiştirir (tek seferde en fazla {ShopifyChatService.MaxChangeItems} "
                + "varyant). price müşterinin ödediği fiyat, compareAtPrice indirimden önceki, sitede üstü çizili görünen fiyattır ve price'tan büyük "
                + "olmalıdır. Verilmeyen fiyat mevcut değerinde kalır; indirimi kaldırmak için removeCompareAtPrice=true ver. Bu bir yazma işlemidir "
                + $"ve sitedeki satış fiyatını değiştirir: önce {ShopifyGetProductsTool} ile mevcut fiyatı göster. " + ApprovalFlowRule
                + " Ürünün bütün bedenleri / renkleri değişecekse her varyantı ayrı satır olarak gönder.",
                ShopifyCredentialHint,
                new()
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Fiyatı değişecek varyantlar.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new()
                            {
                                ["code"] = new() { Type = "string", Description = "Varyantın barkodu (tercih edilir) ya da ürün kodu (SKU)." },
                                ["price"] = new() { Type = "number", Description = "Yeni satış fiyatı (opsiyonel)." },
                                ["compareAtPrice"] = new() { Type = "number", Description = "Yeni üstü çizili fiyat (opsiyonel); satış fiyatından büyük olmalı." },
                                ["removeCompareAtPrice"] = new() { Type = "boolean", Description = "true ise üstü çizili fiyat kaldırılır." }
                            },
                            Required = ["code"]
                        }
                    },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["items"]),
            BuildTool(ShopifyFulfillOrderTool,
                "Shopify siparişinin gönderilmeyi bekleyen bütün ürünlerini kargoya verildi (fulfilled) yapar; istenirse kargo firması ve takip "
                + "bilgisini yazar, müşteriye e-posta gönderir. Bu bir yazma işlemidir ve müşterinin gördüğü sipariş durumunu değiştirir: önce "
                + "siparişi shopify_get_orders ile göster (ödemesi PAID değilse kullanıcıyı uyar). " + ApprovalFlowRule
                + $" Zaten kargoya verilmiş siparişin takip bilgisi ya da kargodaki durumu için {ShopifyUpdateFulfillmentTool} kullan.",
                ShopifyCredentialHint,
                new()
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası, ör. 1001 ya da #1001 (zorunlu)." },
                    ["cargoCompany"] = new() { Type = "string", Description = "Kargo firması (opsiyonel), ör. Yurtiçi Kargo." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel)." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel); takip numarasıyla birlikte verilir." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise müşteriye Shopify'ın gönderi e-postası gider. Varsayılan false." },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["orderNumber"]),
            BuildTool(ShopifyUpdateFulfillmentTool,
                "Shopify siparişinin kargoya verilmiş gönderisinin takip bilgisini (kargo firması, takip numarası, bağlantı) ve / veya kargodaki "
                + "durumunu (yolda, dağıtımda, teslim edildi, teslim edilemedi…) değiştirir. Verilmeyen takip bilgisi mevcut değerinde kalır. Bu bir "
                + "yazma işlemidir ve müşterinin gördüğü durumu değiştirir: önce siparişi shopify_get_orders ile göster. " + ApprovalFlowRule
                + " İptal ve iade bu araçla yapılamaz.",
                ShopifyCredentialHint,
                new()
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası, ör. 1001 ya da #1001 (zorunlu)." },
                    ["fulfillmentNumber"] = new() { Type = "integer", Description = "Gönderinin sipariş içindeki sırası (siparişteki fulfillments[].number); siparişte birden çok gönderi varsa zorunlu." },
                    ["status"] = new() { Type = "string", Enum = [.. ShopifyChatService.FulfillmentEventStatuses], Description = "Kargodaki yeni durum (opsiyonel): CARRIER_PICKED_UP kargo teslim aldı, IN_TRANSIT yolda, OUT_FOR_DELIVERY dağıtımda, ATTEMPTED_DELIVERY teslim denendi, DELAYED gecikti, READY_FOR_PICKUP teslim noktasında, DELIVERED teslim edildi, FAILURE teslim edilemedi." },
                    ["cargoCompany"] = new() { Type = "string", Description = "Kargo firması (opsiyonel)." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel)." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel)." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise takip bilgisi değişince müşteriye e-posta gider. Varsayılan false." },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["orderNumber"])
        ],
        ExecuteShopifyExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteShopifyExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "shopify";

        if (toolName.Equals(ShopifyGetOrderListTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<ShopifyOrderListQuery>(payload) ?? new ShopifyOrderListQuery();
            query = query with
            {
                EndDate = ExtraInclusiveEnd(query.EndDate),
                Limit = ExtraClampPageSize(query.Limit, ShopifyChatService.MaxOrderListPageSize, ShopifyChatService.MaxOrderListPageSize)
            };
            return ExecuteShopifyOrderListAsync(companyId, query, cancellationToken);
        }

        if (toolName.Equals(ShopifyGetSalesSummaryTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<ShopifyDateRangeArgs>(payload) ?? new ShopifyDateRangeArgs();
            return ExecuteTypedAsync(provider, ShopifyGetSalesSummaryTool,
                () => GetShopifySalesSummaryAsync(companyId, args, cancellationToken), r => r.OrderCount, modelData: r => r);
        }

        if (toolName.Equals(ShopifyGetStockLocationsTool, StringComparison.OrdinalIgnoreCase))
            return ExecuteTypedAsync(provider, ShopifyGetStockLocationsTool,
                () => _shopifyChatService.GetLocationsAsync(companyId, cancellationToken), r => r.Count);

        if (toolName.Equals(ShopifyUpdateStocksTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<ShopifyStockChangeRequest>(payload) ?? new ShopifyStockChangeRequest();
            return ExecuteTypedAsync(provider, ShopifyUpdateStocksTool,
                () => _shopifyChatService.ChangeVariantStocksAsync(companyId, request, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(ShopifyUpdatePricesTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<ShopifyPriceChangeRequest>(payload) ?? new ShopifyPriceChangeRequest();
            return ExecuteTypedAsync(provider, ShopifyUpdatePricesTool,
                () => _shopifyChatService.ChangeVariantPricesAsync(companyId, request, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(ShopifyFulfillOrderTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<ShopifyFulfillOrderRequest>(payload) ?? new ShopifyFulfillOrderRequest();
            return ExecuteTypedAsync(provider, ShopifyFulfillOrderTool,
                () => _shopifyChatService.FulfillOrderAsync(companyId, request, cancellationToken), r => r.Fulfillments.Count);
        }

        if (toolName.Equals(ShopifyUpdateFulfillmentTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<ShopifyUpdateFulfillmentRequest>(payload) ?? new ShopifyUpdateFulfillmentRequest();
            return ExecuteTypedAsync(provider, ShopifyUpdateFulfillmentTool,
                () => _shopifyChatService.UpdateFulfillmentAsync(companyId, request, cancellationToken), r => r.Fulfillments.Count);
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

    private sealed record ShopifyOrderArgs(string? OrderNumber = null, string? OrderId = null);

    /// <summary>
    /// Sipariş listesi: kayıtlar sohbette sipariş tablosu olarak çizilir (<c>AiChatRenderPayloadBuilder</c>); toplam sayı "kaç sipariş"
    /// sorusunu cevaplar, root'taki hasNextPage / endCursor Excel'e aktarmada sayfalamayı sürdürür.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteShopifyOrderListAsync(Guid companyId, ShopifyOrderListQuery query, CancellationToken cancellationToken)
    {
        try
        {
            var page = await _shopifyChatService.ListOrdersAsync(companyId, query, cancellationToken);
            return MarketplaceToolResult.Ok("shopify", ShopifyGetOrderListTool, JsonSerializer.Serialize(page), page.Orders.Count) with
            {
                TotalCount = page.TotalCount,
                ModelDataJson = SerializeModelData(page)
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return MarketplaceToolResult.Fail("shopify", ShopifyGetOrderListTool, ex.Message);
        }
    }

    /// <summary>Tek sipariş, numarasıyla (#1001) ya da Shopify kimliğiyle; ekranda sipariş kartı olarak çizilir.</summary>
    private async Task<MarketplaceToolResult> ExecuteShopifyOrderAsync(Guid companyId, string payload, CancellationToken cancellationToken)
    {
        var args = DeserializeOrDefault<ShopifyOrderArgs>(payload) ?? new ShopifyOrderArgs();
        if ((NullIfBlank(args.OrderNumber) ?? NullIfBlank(args.OrderId)) is not { } reference)
            return MarketplaceToolResult.Fail("shopify", ShopifyGetOrdersTool, "orderNumber (ör. 1001) ya da orderId zorunludur.");

        try
        {
            if (await _shopifyChatService.FindOrderAsync(companyId, reference, cancellationToken) is not { } order)
            {
                return MarketplaceToolResult.Ok("shopify", ShopifyGetOrdersTool, "{}", 0) with
                {
                    IsShownOnScreen = false,
                    ModelResultJson = JsonSerializer.Serialize(
                        new { success = true, found = false, message = $"{reference} numaralı sipariş Shopify'da bulunamadı." }, IkasMcpResultJsonOptions)
                };
            }

            return MarketplaceToolResult.Ok("shopify", ShopifyGetOrdersTool, JsonSerializer.Serialize(order), 1) with
            {
                ModelDataJson = SerializeModelData(order)
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return MarketplaceToolResult.Fail("shopify", ShopifyGetOrdersTool, ex.Message);
        }
    }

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
