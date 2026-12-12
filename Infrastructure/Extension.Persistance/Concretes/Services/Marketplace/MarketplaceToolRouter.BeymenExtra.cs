using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Beymen ek tool'ları: ürün listesi, sipariş alan ürünler ve siparişlerden müşteri arama.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string BeymenCredentialHint = "Gerekli ayarlar: api_key, api_secret, siteurl (opsiyonel).";
    private const string BeymenGetProductsTool = "beymen_get_products";
    private const string BeymenGetOrderedProductsTool = "beymen_get_ordered_products";
    private const string BeymenGetCustomersTool = "beymen_get_customers";
    private const int BeymenProductDefaultPageSize = 20;
    private const int BeymenOrderedProductsDefaultRequests = 5;
    private const int BeymenOrderedProductsMaxRows = 100;

    private sealed record BeymenProductListArgs(
        string? Barcode = null,
        string? ModelCode = null,
        string? StockCode = null,
        string? Status = null,
        int Page = 0,
        int Size = BeymenProductDefaultPageSize);

    private sealed record BeymenOrderedProductsArgs(DateTime? StartDate = null, DateTime? EndDate = null, int Page = 0);

    private ProviderToolSet CreateBeymenToolSet() =>
        new("beymen",
        [
            BuildTool(BeymenGetProductsTool,
                "Beymen'deki ürünleri listeler: ad, barkod, model / stok kodu, marka, kategori, renk, beden, fiyat, stok ve durum. "
                + "Stok, fiyat ve \"onay bekleyen / satışta olmayan / tükenen ürünler\" sorularında kullan. modelCode verilirse modelin tüm "
                + "renk / beden varyantları döner; filtre verilmezse tüm ürünler sayfalı gelir.",
                BeymenCredentialHint,
                new()
                {
                    ["barcode"] = new() { Type = "string", Description = "Varyant barkodu (opsiyonel)." },
                    ["modelCode"] = new() { Type = "string", Description = "Model kodu (opsiyonel)." },
                    ["stockCode"] = new() { Type = "string", Description = "Satıcı stok kodu (opsiyonel)." },
                    ["status"] = new() { Type = "string", Enum = ["OnSale", "NotOnSale", "OutOfStock", "WaitingBeymenApproval", "WaitingRevised", "NotSelectedBeymen"], Description = "Ürün durumu (opsiyonel): satışta, satışta değil, stok yok, Beymen onayı bekliyor, düzeltme bekliyor, Beymen seçmedi." },
                    ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 20, en fazla 100." }
                }),
            BuildTool(BeymenGetOrderedProductsTool,
                "Beymen'de verilen tarih aralığında sipariş alan modellerin ürün kartlarını (tüm varyantları, güncel stok ve fiyatla) listeler. "
                + "\"Bu hafta Beymen'de hangi ürünler satıldı\" gibi sorularda kullan; satılan adet dönmez. Siparişler taranarak bulunur; "
                + "hasMore=true ise nextPage değerini page alanına vererek devam et, isListTruncated=true ise aralığı daralt.",
                BeymenCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi başlangıcı (zorunlu)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi bitişi (zorunlu); yalnız gün verilirse o gün dahil." },
                    ["page"] = new() { Type = "integer", Description = "Taramaya başlanacak 0 tabanlı sipariş sayfası. Varsayılan 0." }
                },
                ["startDate", "endDate"]),
            BuildTool(BeymenGetCustomersTool,
                "Beymen " + ExtraCustomerToolDescription,
                BeymenCredentialHint,
                BuildExtraCustomerProperties(supportsIdAndEmail: false, defaultDays: 30))
        ],
        ExecuteBeymenExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteBeymenExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "beymen";

        if (toolName.Equals(BeymenGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<BeymenProductListArgs>(payload) ?? new BeymenProductListArgs();
            var query = new BeymenProductQuery(
                args.Barcode,
                args.ModelCode,
                args.StockCode,
                args.Status,
                Math.Max(0, args.Page),
                ExtraClampPageSize(args.Size, BeymenProductDefaultPageSize, 100));

            return ExecuteTypedAsync(provider, BeymenGetProductsTool,
                async () =>
                {
                    var response = await _beymenService.GetProductsAsync(companyId, query, cancellationToken);
                    return new
                    {
                        total = response.Total,
                        pageCount = response.PageCount,
                        page = query.Page,
                        products = response.Items.Select(CompactBeymenProduct).ToList()
                    };
                },
                r => r.products.Count);
        }

        if (toolName.Equals(BeymenGetOrderedProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<BeymenOrderedProductsArgs>(payload) ?? new BeymenOrderedProductsArgs();
            if (args.StartDate is null || args.EndDate is null)
                return Task.FromResult(MarketplaceToolResult.Fail(provider, BeymenGetOrderedProductsTool, "startDate ve endDate zorunludur."));

            var query = new BeymenProductDateRangeQuery(
                args.StartDate.Value,
                ExtraInclusiveEnd(args.EndDate)!.Value,
                Math.Max(0, args.Page),
                BeymenOrderedProductsDefaultRequests);

            return ExecuteTypedAsync(provider, BeymenGetOrderedProductsTool,
                async () =>
                {
                    var response = await _beymenService.GetProductsByDateRangeAsync(companyId, query, cancellationToken);
                    return new
                    {
                        startDate = response.StartDate,
                        endDate = response.EndDate,
                        scannedOrderCount = response.ScannedOrderCount,
                        hasMore = response.HasMore,
                        nextPage = response.NextPage,
                        totalProducts = response.Products.Count,
                        isListTruncated = response.Products.Count > BeymenOrderedProductsMaxRows,
                        products = response.Products.Take(BeymenOrderedProductsMaxRows).Select(CompactBeymenProduct).ToList()
                    };
                },
                r => r.products.Count);
        }

        if (toolName.Equals(BeymenGetCustomersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<BeymenCustomerQuery>(payload) ?? new BeymenCustomerQuery();
            query = query with { EndDate = ExtraInclusiveEnd(query.EndDate) };
            return ExecuteTypedAsync(provider, BeymenGetCustomersTool,
                async () => CompactExtraCustomers(await _beymenService.GetCustomersAsync(companyId, query, cancellationToken)), _ => null);
        }

        return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen Beymen tool'u."));
    }

    private static object CompactBeymenProduct(BeymenCatalogProduct product) => new
    {
        name = product.Name,
        barcode = product.Barcode,
        modelCode = product.ModelCode,
        stockCode = product.StockCode,
        brand = product.Brand?.Name,
        category = product.Category?.Name,
        color = product.PlatformColor?.Name ?? product.MerchantColorCode,
        size = product.Size?.Name,
        salesPrice = product.SalesPrice?.Value,
        platformSalesPrice = product.PlatformSalesPrice?.Value,
        currency = product.SalesPrice?.Currency,
        stock = product.Stock?.Count,
        status = product.Status,
        subStatus = product.SubStatus
    };
}
