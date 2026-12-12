using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Hepsiburada ek tool'ları: sipariş listesi, katalog, listing (stok / fiyat / satış durumu), stok güncelleme
/// ve siparişlerden müşteri arama.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string HepsiburadaCredentialHint = "Gerekli ayarlar: seller_id, api_key, user_agent.";
    private const string HepsiburadaGetOrderListTool = "hepsiburada_get_order_list";
    private const string HepsiburadaGetProductsTool = "hepsiburada_get_products";
    private const string HepsiburadaGetOrderedProductsTool = "hepsiburada_get_ordered_products";
    private const string HepsiburadaGetListingsTool = "hepsiburada_get_listings";
    private const string HepsiburadaGetProductStockTool = "hepsiburada_get_product_stock";
    private const string HepsiburadaUpdateStockTool = "hepsiburada_update_stock";
    private const string HepsiburadaGetStockUploadResultTool = "hepsiburada_get_stock_upload_result";
    private const string HepsiburadaGetCustomersTool = "hepsiburada_get_customers";

    private static readonly TimeSpan HepsiburadaOrderListMaxWindow = TimeSpan.FromHours(24);

    private sealed record HepsiburadaOrderListArgs(DateTime? StartDate = null, DateTime? EndDate = null, int Offset = 0, int Limit = 50);

    private sealed record HepsiburadaOrderedProductsArgs(DateTime? StartDate = null, DateTime? EndDate = null, int Page = 0, int Size = 10);

    private sealed record HepsiburadaListingArgs(string? MerchantSkus = null, string? HepsiburadaSkus = null, int Offset = 0, int Limit = 50);

    private sealed record HepsiburadaStockItemArgs(string? Barcode = null, string? MerchantSku = null, int? AvailableStock = null);

    private sealed record HepsiburadaStockUpdateArgs(List<HepsiburadaStockItemArgs>? Items = null);

    private ProviderToolSet CreateHepsiburadaToolSet() =>
        new("hepsiburada",
        [
            BuildTool(HepsiburadaGetOrderListTool,
                "Hepsiburada siparişlerini (sipariş satırı bazında) tarih aralığıyla listeler: sipariş / paket numarası, tarih, durum, ürün, "
                + "adet, tutar, müşteri adı, kargo firması, son kargolama tarihi. \"Bugün gelen Hepsiburada siparişleri\" gibi sorularda kullan. "
                + "Tek çağrıda en fazla 24 saatlik aralık verilebilir; daha uzun dönem için günlere bölüp ayrı ayrı çağır. "
                + "totalCount > offset + limit ise sonraki sayfa için offset'i artır.",
                HepsiburadaCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi başlangıcı (örn. 2026-12-12T00:00:00)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi bitişi; başlangıçtan en fazla 24 saat sonra. Yalnız gün verilirse o gün dahil." },
                    ["offset"] = new() { Type = "integer", Description = "Atlanacak kayıt sayısı. Varsayılan 0." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50, en fazla 100." }
                }),
            BuildTool(HepsiburadaGetProductsTool,
                "Hepsiburada kataloğundaki ürünleri listeler: ad, marka, kategori, fiyat, durum, varyant özellikleri (renk / beden). "
                + "Belirli ürün için barcode, merchantSku veya hepsiburadaSku ver; filtre verilmezse katalog sayfalı döner.",
                HepsiburadaCredentialHint,
                new()
                {
                    ["barcode"] = new() { Type = "string", Description = "Barkod." },
                    ["merchantSku"] = new() { Type = "string", Description = "Satıcı stok kodu (SKU)." },
                    ["hepsiburadaSku"] = new() { Type = "string", Description = "Hepsiburada SKU (HB ile başlar)." },
                    ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 20, en fazla 100." }
                }),
            BuildTool(HepsiburadaGetOrderedProductsTool,
                "Hepsiburada'da verilen tarih aralığında sipariş alan ürünleri katalog bilgisiyle listeler (en fazla 31 gün). "
                + "\"Bu hafta Hepsiburada'da hangi ürünler satıldı\" gibi sorularda kullan. Her ürün için ayrı katalog isteği atıldığından "
                + "sayfa boyutunu küçük tut; hasMore=true ise page'i artır, isScanTruncated=true ise aralığı daralt.",
                HepsiburadaCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (zorunlu)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (zorunlu); yalnız gün verilirse o gün dahil." },
                    ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 10, en fazla 100." }
                },
                ["startDate", "endDate"]),
            BuildTool(HepsiburadaGetListingsTool,
                "Hepsiburada'daki satış kayıtlarını (listing) listeler: satıcı / Hepsiburada SKU, fiyat, satılabilir stok, kargoya verme süresi, "
                + "satışta mı (isSalable), kilitli / askıda / dondurulmuş mu. \"Satışa kapalı ürünler\", \"stoğu biten listingler\" gibi "
                + "sorularda filtresiz sayfa sayfa çek. Ürün adı dönmez; ad için hepsiburada_get_products kullan.",
                HepsiburadaCredentialHint,
                new()
                {
                    ["merchantSkus"] = new() { Type = "string", Description = "Virgülle ayrılmış satıcı SKU listesi (opsiyonel)." },
                    ["hepsiburadaSkus"] = new() { Type = "string", Description = "Virgülle ayrılmış Hepsiburada SKU listesi (opsiyonel)." },
                    ["offset"] = new() { Type = "integer", Description = "Atlanacak kayıt sayısı. Varsayılan 0." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50, en fazla 100." }
                }),
            BuildTool(HepsiburadaGetProductStockTool,
                "Hepsiburada'da bir ürünün stok ve fiyatını barkod veya ürün koduyla çeker; ürün kodu verilirse tüm varyantlar ve toplam stok döner. "
                + "Hepsiburada stok sorularında öncelikle bunu kullan. barcode veya productCode'dan biri zorunludur.",
                HepsiburadaCredentialHint,
                new()
                {
                    ["barcode"] = new() { Type = "string", Description = "Barkod." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün kodu: HB ile başlıyorsa Hepsiburada SKU, değilse satıcı SKU." }
                }),
            BuildTool(HepsiburadaUpdateStockTool,
                "Hepsiburada'da barkod veya satıcı SKU bazlı satılabilir stok adedini günceller. Bu bir yazma işlemidir ve ürünün satıştaki "
                + "stoğunu değiştirir: önce hepsiburada_get_product_stock ile mevcut stoğu göster, yalnızca kullanıcı ürünleri ve yeni adetleri "
                + "açıkça onayladıktan sonra çağır. İşlem asenkron çalışır ve bir yükleme id'si döner; sonucu "
                + "hepsiburada_get_stock_upload_result ile kontrol et.",
                HepsiburadaCredentialHint,
                new()
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Güncellenecek satırlar (en az 1). Sadece barkod verilen satır en fazla 100 olabilir.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["barcode"] = new() { Type = "string", Description = "Barkod (merchantSku yoksa zorunlu)." },
                                ["merchantSku"] = new() { Type = "string", Description = "Satıcı SKU (barcode yoksa zorunlu)." },
                                ["availableStock"] = new() { Type = "integer", Description = "Yeni satılabilir stok adedi (zorunlu, 0 veya üstü)." }
                            },
                            Required = ["availableStock"]
                        }
                    }
                },
                ["items"]),
            BuildTool(HepsiburadaGetStockUploadResultTool,
                "hepsiburada_update_stock ile gönderilen stok güncellemesinin işlenme sonucunu (durum, hatalı satırlar) çeker.",
                HepsiburadaCredentialHint,
                new()
                {
                    ["uploadId"] = new() { Type = "string", Description = "hepsiburada_update_stock yanıtındaki id (zorunlu)." }
                },
                ["uploadId"]),
            BuildTool(HepsiburadaGetCustomersTool,
                "Hepsiburada " + ExtraCustomerToolDescription,
                HepsiburadaCredentialHint,
                BuildExtraCustomerProperties(supportsIdAndEmail: true, defaultDays: 3))
        ],
        ExecuteHepsiburadaExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteHepsiburadaExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "hepsiburada";

        if (toolName.Equals(HepsiburadaGetOrderListTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<HepsiburadaOrderListArgs>(payload) ?? new HepsiburadaOrderListArgs();
            var endDate = ExtraInclusiveEnd(args.EndDate);
            if (args.StartDate.HasValue && endDate.HasValue && endDate.Value - args.StartDate.Value > HepsiburadaOrderListMaxWindow)
                return Task.FromResult(MarketplaceToolResult.Fail(provider, HepsiburadaGetOrderListTool,
                    "Hepsiburada tek çağrıda en fazla 24 saatlik sipariş aralığı kabul eder; aralığı günlere bölüp ayrı ayrı sorgula."));

            var query = new HepsiburadaOrderListQuery(args.StartDate, endDate, Math.Max(0, args.Offset), ExtraClampPageSize(args.Limit, 50, 100));
            return ExecuteTypedAsync(provider, HepsiburadaGetOrderListTool,
                async () =>
                {
                    var page = await _hepsiburadaService.GetOrderListAsync(companyId, query, cancellationToken);
                    return new
                    {
                        totalCount = page?.TotalCount ?? 0,
                        offset = query.Offset,
                        limit = query.Limit,
                        items = (page?.Items ?? []).Select(item => new
                        {
                            orderNumber = item.OrderNumber,
                            packageNumber = item.PackageNumber,
                            orderDate = item.OrderDate,
                            status = item.Status,
                            productName = item.Name,
                            merchantSku = item.MerchantSku,
                            barcode = item.ProductBarcode ?? item.Barcode,
                            quantity = item.Quantity,
                            totalPrice = item.TotalPrice?.Amount,
                            currency = item.TotalPrice?.Currency,
                            customerName = item.CustomerName,
                            cargoCompany = item.CargoCompanyModel?.Name ?? item.CargoCompany,
                            agreedDeliveryDate = item.DueDate,
                            isCancellable = item.IsCancellable
                        }).ToList()
                    };
                },
                r => r.items.Count);
        }

        if (toolName.Equals(HepsiburadaGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaProductQuery>(payload) ?? new HepsiburadaProductQuery();
            query = query with { Page = Math.Max(0, query.Page), Size = ExtraClampPageSize(query.Size, 20, 100) };
            return ExecuteTypedAsync(provider, HepsiburadaGetProductsTool,
                async () =>
                {
                    var response = await _hepsiburadaService.GetProductsAsync(companyId, query, cancellationToken);
                    return new
                    {
                        totalElements = response?.TotalElements,
                        totalPages = response?.TotalPages,
                        page = query.Page,
                        products = (response?.Data ?? []).Select(CompactHepsiburadaProduct).ToList()
                    };
                },
                r => r.products.Count);
        }

        if (toolName.Equals(HepsiburadaGetOrderedProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<HepsiburadaOrderedProductsArgs>(payload) ?? new HepsiburadaOrderedProductsArgs();
            if (args.StartDate is null || args.EndDate is null)
                return Task.FromResult(MarketplaceToolResult.Fail(provider, HepsiburadaGetOrderedProductsTool, "startDate ve endDate zorunludur."));

            var query = new HepsiburadaProductDateRangeQuery(args.StartDate.Value, ExtraInclusiveEnd(args.EndDate)!.Value, Math.Max(0, args.Page), ExtraClampPageSize(args.Size, 10, 100));
            return ExecuteTypedAsync(provider, HepsiburadaGetOrderedProductsTool,
                async () =>
                {
                    var response = await _hepsiburadaService.GetProductsByDateRangeAsync(companyId, query, cancellationToken);
                    return new
                    {
                        startDate = response.StartDate,
                        endDate = response.EndDate,
                        totalCount = response.TotalCount,
                        page = response.Page,
                        hasMore = response.HasMore,
                        isScanTruncated = response.IsScanTruncated,
                        products = response.Products.Select(CompactHepsiburadaProduct).ToList()
                    };
                },
                r => r.products.Count);
        }

        if (toolName.Equals(HepsiburadaGetListingsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<HepsiburadaListingArgs>(payload) ?? new HepsiburadaListingArgs();
            var query = new HepsiburadaListingQuery(
                SplitHepsiburadaSkus(args.MerchantSkus),
                SplitHepsiburadaSkus(args.HepsiburadaSkus),
                Math.Max(0, args.Offset),
                ExtraClampPageSize(args.Limit, 50, 100));

            return ExecuteTypedAsync(provider, HepsiburadaGetListingsTool,
                async () =>
                {
                    var response = await _hepsiburadaService.GetListingsAsync(companyId, query, cancellationToken);
                    return new
                    {
                        totalCount = response?.TotalCount,
                        offset = query.Offset,
                        limit = query.Limit,
                        listings = (response?.Listings ?? []).Select(listing => new
                        {
                            merchantSku = listing.MerchantSku,
                            hepsiburadaSku = listing.HepsiburadaSku,
                            price = listing.Price,
                            availableStock = listing.AvailableStock,
                            dispatchTime = listing.DispatchTime,
                            maximumPurchasableQuantity = listing.MaximumPurchasableQuantity,
                            isSalable = listing.IsSalable,
                            isLocked = listing.IsLocked,
                            isSuspended = listing.IsSuspended,
                            isFrozen = listing.IsFrozen
                        }).ToList()
                    };
                },
                r => r.listings.Count);
        }

        if (toolName.Equals(HepsiburadaGetProductStockTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaProductStockQuery>(payload) ?? new HepsiburadaProductStockQuery();
            return ExecuteTypedAsync(provider, HepsiburadaGetProductStockTool,
                () => _hepsiburadaService.GetProductStockAsync(companyId, query, cancellationToken), r => r.Items.Count);
        }

        if (toolName.Equals(HepsiburadaUpdateStockTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<HepsiburadaStockUpdateArgs>(payload) ?? new HepsiburadaStockUpdateArgs();
            var items = args.Items ?? [];

            // Adet verilmeyen satır 0'a çekilmesin: eksik adet istek gönderilmeden reddedilir.
            var missing = items.FirstOrDefault(item => item.AvailableStock is null);
            if (missing is not null)
                return Task.FromResult(MarketplaceToolResult.Fail(provider, HepsiburadaUpdateStockTool,
                    $"{missing.MerchantSku ?? missing.Barcode ?? "Satır"} için availableStock zorunludur."));

            var request = new HepsiburadaStockUpdateRequest(items
                .Select(item => new HepsiburadaStockUpdateItem(item.AvailableStock!.Value, item.Barcode, item.MerchantSku))
                .ToList());

            return ExecuteTypedAsync(provider, HepsiburadaUpdateStockTool,
                () => _hepsiburadaService.UpdateStockAsync(companyId, request, cancellationToken), _ => request.Items.Count);
        }

        if (toolName.Equals(HepsiburadaGetStockUploadResultTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaUploadResultQuery>(payload) ?? new HepsiburadaUploadResultQuery();
            return ExecuteTypedAsync(provider, HepsiburadaGetStockUploadResultTool,
                () => _hepsiburadaService.GetStockUploadResultAsync(companyId, query.UploadId ?? string.Empty, cancellationToken), r => r?.Total);
        }

        if (toolName.Equals(HepsiburadaGetCustomersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<HepsiburadaCustomerQuery>(payload) ?? new HepsiburadaCustomerQuery();
            return ExecuteTypedAsync(provider, HepsiburadaGetCustomersTool,
                async () => CompactExtraCustomers(await _hepsiburadaService.GetCustomersAsync(companyId, query, cancellationToken)), _ => null);
        }

        return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen Hepsiburada tool'u."));
    }

    private static object CompactHepsiburadaProduct(HepsiburadaCatalogProduct product) => new
    {
        merchantSku = product.MerchantSku,
        barcode = product.Barcode,
        hepsiburadaSku = product.HepsiburadaSku,
        productName = product.ProductName,
        brand = product.Brand,
        categoryName = product.CategoryName,
        price = product.Price,
        status = product.Status,
        variantAttributes = product.VariantTypeAttributes
            .Where(attribute => !string.IsNullOrWhiteSpace(attribute.Value))
            .Select(attribute => $"{attribute.Name}: {attribute.Value}")
            .ToList(),
        imageUrl = product.Images.FirstOrDefault()
    };

    private static List<string>? SplitHepsiburadaSkus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var skus = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return skus.Count == 0 ? null : skus;
    }
}
