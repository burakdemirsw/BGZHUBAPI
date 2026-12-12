using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Boyner ek tool'ları: tarihe göre ürün, stok / fiyat güncelleme ve siparişlerden müşteri arama.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string BoynerCredentialHint = "Gerekli ayarlar: seller_id, client_id/client_secret (veya api_key/api_secret).";
    private const string BoynerGetProductsByDateTool = "boyner_get_products_by_date";
    private const string BoynerUpdatePriceAndInventoryTool = "boyner_update_price_and_inventory";
    private const string BoynerGetCustomersTool = "boyner_get_customers";

    private sealed record BoynerProductsByDateArgs(
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        string? DateQueryType = null,
        int Page = 0,
        int Size = 50);

    private sealed record BoynerPriceStockItemArgs(
        string? Barcode = null,
        int? Quantity = null,
        decimal? SalePrice = null,
        decimal? ListPrice = null);

    private sealed record BoynerPriceStockUpdateArgs(List<BoynerPriceStockItemArgs>? Items = null);

    private ProviderToolSet CreateBoynerToolSet() =>
        new("boyner",
        [
            BuildTool(BoynerGetProductsByDateTool,
                "Boyner'de tarih aralığında oluşturulan veya güncellenen ürünleri stok, fiyat ve satış durumuyla listeler. \"Bu hafta Boyner'e "
                + "eklenen ürünler\" gibi sorularda kullan. startDate veya endDate'ten en az biri zorunludur.",
                BoynerCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi; yalnız gün verilirse o gün dahil." },
                    ["dateQueryType"] = new() { Type = "string", Enum = ["CREATED_DATE", "LAST_MODIFIED_DATE"], Description = "Oluşturulma (varsayılan) veya son güncellenme tarihi." },
                    ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50, en fazla 100." }
                }),
            BuildTool(BoynerUpdatePriceAndInventoryTool,
                "Boyner'de barkod bazlı stok ve fiyat günceller. Bu bir yazma işlemidir ve ürünün satıştaki stok / fiyatını değiştirir: önce "
                + "boyner_get_product_stock ile mevcut değerleri göster, yalnızca kullanıcı barkodları ve yeni değerleri açıkça onayladıktan "
                + "sonra çağır. Her satırda quantity, salePrice ve listPrice birlikte zorunludur; değişmeyecek alan için mevcut değeri aynen "
                + "gönder, tahmin etme. salePrice listPrice'tan büyük olamaz. İşlem asenkron çalışır ve batchRequestId döner; sonucu "
                + "boyner_get_batch_request_result ile kontrol et.",
                BoynerCredentialHint,
                new()
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Güncellenecek satırlar (en az 1, en fazla 1000).",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new Dictionary<string, OpenAiPropertyDefinition>
                            {
                                ["barcode"] = new() { Type = "string", Description = "Varyant barkodu (zorunlu)." },
                                ["quantity"] = new() { Type = "integer", Description = "Satılabilir stok adedi (zorunlu, 0 veya üstü)." },
                                ["salePrice"] = new() { Type = "number", Description = "Satış fiyatı (zorunlu)." },
                                ["listPrice"] = new() { Type = "number", Description = "Liste fiyatı, üstü çizili fiyat (zorunlu)." }
                            },
                            Required = ["barcode", "quantity", "salePrice", "listPrice"]
                        }
                    }
                },
                ["items"]),
            BuildTool(BoynerGetCustomersTool,
                "Boyner " + ExtraCustomerToolDescription,
                BoynerCredentialHint,
                BuildExtraCustomerProperties(supportsIdAndEmail: true, defaultDays: 14))
        ],
        ExecuteBoynerExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteBoynerExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "boyner";

        if (toolName.Equals(BoynerGetProductsByDateTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<BoynerProductsByDateArgs>(payload) ?? new BoynerProductsByDateArgs();
            if (args.StartDate is null && args.EndDate is null)
                return Task.FromResult(MarketplaceToolResult.Fail(provider, BoynerGetProductsByDateTool, "startDate veya endDate zorunludur."));

            var query = new BoynerProductQuery(
                Page: Math.Max(0, args.Page),
                Size: ExtraClampPageSize(args.Size, 50, 100),
                StartDate: args.StartDate,
                EndDate: ExtraInclusiveEnd(args.EndDate),
                DateQueryType: args.DateQueryType);

            return ExecuteTypedAsync(provider, BoynerGetProductsByDateTool,
                async () =>
                {
                    var response = await _boynerService.GetProductsAsync(companyId, query, cancellationToken);
                    return new
                    {
                        totalElements = response?.TotalElements,
                        totalPages = response?.TotalPages,
                        page = query.Page,
                        products = (response?.Content ?? []).Select(CompactBoynerProduct).ToList()
                    };
                },
                r => r.products.Count);
        }

        if (toolName.Equals(BoynerUpdatePriceAndInventoryTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<BoynerPriceStockUpdateArgs>(payload) ?? new BoynerPriceStockUpdateArgs();
            var items = args.Items ?? [];

            // Eksik adet 0'a, eksik fiyat boşa dönüşmesin: satır istek gönderilmeden reddedilir.
            var missing = items.FirstOrDefault(item =>
                string.IsNullOrWhiteSpace(item.Barcode) || item.Quantity is null || item.SalePrice is null || item.ListPrice is null);
            if (missing is not null)
                return Task.FromResult(MarketplaceToolResult.Fail(provider, BoynerUpdatePriceAndInventoryTool,
                    $"{NullIfBlank(missing.Barcode) ?? "Satır"} için barcode, quantity, salePrice ve listPrice zorunludur. "
                    + "Değişmeyecek alanların mevcut değerini boyner_get_product_stock ile al."));

            var request = new BoynerPriceAndInventoryRequest(items
                .Select(item => new BoynerPriceAndInventoryItem(item.Barcode!, item.Quantity!.Value, item.SalePrice, item.ListPrice))
                .ToList());

            return ExecuteTypedAsync(provider, BoynerUpdatePriceAndInventoryTool,
                () => _boynerService.UpdatePriceAndInventoryAsync(companyId, request, cancellationToken), _ => request.Items.Count);
        }

        if (toolName.Equals(BoynerGetCustomersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<BoynerCustomerQuery>(payload) ?? new BoynerCustomerQuery();
            query = query with { EndDate = ExtraInclusiveEnd(query.EndDate) };
            return ExecuteTypedAsync(provider, BoynerGetCustomersTool,
                async () => CompactExtraCustomers(await _boynerService.GetCustomersAsync(companyId, query, cancellationToken)), _ => null);
        }

        return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen Boyner tool'u."));
    }

    private static object CompactBoynerProduct(BoynerProduct product) => new
    {
        title = product.Title,
        barcode = product.Barcode,
        stockCode = product.StockCode,
        productMainId = product.ProductMainId,
        brand = product.Brand,
        categoryName = product.CategoryName,
        color = product.Color,
        size = product.Size,
        quantity = product.Quantity,
        salePrice = product.SalePrice,
        listPrice = product.ListPrice,
        isApproved = product.IsApproved,
        isOnSale = product.IsOnSale,
        isLocked = product.IsLocked,
        createdDate = MarketplaceCustomerAggregator.FromUnixMilliseconds(product.CreateDateTime),
        lastUpdateDate = MarketplaceCustomerAggregator.FromUnixMilliseconds(product.LastUpdateDate)
    };
}
