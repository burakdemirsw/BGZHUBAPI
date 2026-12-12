using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Trendyol ek tool'ları: sipariş adedi özeti, onaylı ürün içerikleri (komisyon, kilit nedeni, tarih
/// filtresi) ve siparişlerden müşteri arama.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string TrendyolCredentialHint = "Gerekli ayarlar: api_key, api_secret, seller_id.";
    private const string TrendyolGetProductsTool = "trendyol_get_products";
    private const string TrendyolGetCustomersTool = "trendyol_get_customers";
    private const string TrendyolGetOrderSummaryTool = "trendyol_get_order_summary";
    private const int TrendyolProductDefaultPageSize = 20;

    private sealed record TrendyolProductListArgs(
        string? Barcode = null,
        string? ProductCode = null,
        string? StockCode = null,
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        string? DateQueryType = null,
        string? Status = null,
        string? NextPageToken = null,
        int Page = 0,
        int Size = TrendyolProductDefaultPageSize);

    private ProviderToolSet CreateTrendyolToolSet() =>
        new("trendyol",
        [
            BuildTool(TrendyolGetProductsTool,
                "Trendyol'daki onaylı ürünlerin içerik bilgisini varyantlarıyla listeler: ad, marka, kategori, komisyon oranı, KDV, satışta mı, "
                + "kilitli mi ve kilit nedeni, arşiv / kara liste durumu, ihlal, ürün linki, oluşturulma / değişme tarihi. \"Bu hafta eklenen "
                + "ürünler\", \"kilitli ürünler neden kilitli\", \"bu ürünün komisyonu kaç\" gibi sorularda kullan. Yalnız stok ve fiyat "
                + "soruluyorsa trendyol_get_products_inventory kullan.",
                TrendyolCredentialHint,
                new()
                {
                    ["barcode"] = new() { Type = "string", Description = "Varyant barkodu (opsiyonel)." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün (model) kodu, productMainId (opsiyonel)." },
                    ["stockCode"] = new() { Type = "string", Description = "Satıcı stok kodu (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Tarih filtresi başlangıcı (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Tarih filtresi bitişi (opsiyonel); yalnız gün verilirse o gün dahil." },
                    ["dateQueryType"] = new() { Type = "string", Enum = ["VARIANT_CREATED_DATE", "VARIANT_MODIFIED_DATE", "CONTENT_MODIFIED_DATE"], Description = "Tarihin uygulanacağı alan: varyant oluşturulma, varyant değişme, içerik değişme." },
                    ["status"] = new() { Type = "string", Enum = ["archived", "blacklisted", "locked", "onSale", "notOnSale"], Description = "Ürün durumu (opsiyonel)." },
                    ["page"] = new() { Type = "integer", Description = "0 tabanlı sayfa numarası. Varsayılan 0." },
                    ["size"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 20, en fazla 100." },
                    ["nextPageToken"] = new() { Type = "string", Description = "page × size 10.000'i aşınca önceki yanıttaki nextPageToken." }
                }),
            BuildTool(TrendyolGetCustomersTool,
                "Trendyol " + ExtraCustomerToolDescription,
                TrendyolCredentialHint,
                BuildExtraCustomerProperties(supportsIdAndEmail: true, defaultDays: 14)),
            BuildTool(TrendyolGetOrderSummaryTool,
                "Trendyol'da verilen tarihlerde verilen siparişleri sayar: tekil sipariş adedi (orderCount), iptal edilen (cancelledOrderCount), "
                + "iptaller hariç kalan (activeOrderCount; yalnız bir kısmı iptal edilenler partiallyCancelledOrderCount olarak bunun "
                + "içindedir), paket adedi ve duruma göre paket dağılımı. \"Bugün kaç siparişim var\", \"dün kaç "
                + "sipariş geldi\", \"bu hafta kaç sipariş iptal oldu\" gibi sayı sorularında sipariş listeleme araçlarını değil bunu kullan. "
                + "Sipariş adedi olarak orderCount'u söyle, iptal varsa ayrıca belirt. isTruncated=true ise sayılar eksiktir; bunu söyle ve "
                + "aralığı daraltmasını öner.",
                TrendyolCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi başlangıcı (zorunlu, Türkiye saati). Dönem söylenmediyse bugünün başlangıcı." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi bitişi (zorunlu); yalnız gün verilirse o gün dahil." }
                },
                ["startDate", "endDate"])
        ],
        ExecuteTrendyolExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteTrendyolExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "trendyol";

        if (toolName.Equals(TrendyolGetProductsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TrendyolProductListArgs>(payload) ?? new TrendyolProductListArgs();
            var query = new TrendyolApprovedProductQuery(
                Barcode: args.Barcode,
                ProductCode: args.ProductCode,
                StockCode: args.StockCode,
                StartDate: args.StartDate,
                EndDate: ExtraInclusiveEnd(args.EndDate),
                DateQueryType: args.DateQueryType,
                Status: args.Status,
                NextPageToken: args.NextPageToken,
                Page: Math.Max(0, args.Page),
                Size: ExtraClampPageSize(args.Size, TrendyolProductDefaultPageSize, 100));

            return ExecuteTypedAsync(provider, TrendyolGetProductsTool,
                async () =>
                {
                    var response = await _trendyolService.GetApprovedProductsAsync(companyId, query, cancellationToken);
                    return new
                    {
                        totalElements = response?.TotalElements,
                        totalPages = response?.TotalPages,
                        page = query.Page,
                        nextPageToken = response?.NextPageToken,
                        products = (response?.Content ?? []).Select(CompactTrendyolProduct).ToList()
                    };
                },
                r => r.products.Count);
        }

        if (toolName.Equals(TrendyolGetCustomersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolCustomerQuery>(payload) ?? new TrendyolCustomerQuery();
            query = query with { EndDate = ExtraInclusiveEnd(query.EndDate) };
            return ExecuteTypedAsync(provider, TrendyolGetCustomersTool,
                async () => CompactExtraCustomers(await _trendyolService.GetCustomersAsync(companyId, query, cancellationToken)), _ => null);
        }

        if (toolName.Equals(TrendyolGetOrderSummaryTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TrendyolOrderSummaryQuery>(payload) ?? new TrendyolOrderSummaryQuery();
            return ExecuteTypedAsync(provider, TrendyolGetOrderSummaryTool,
                () => _trendyolService.GetOrderSummaryAsync(companyId, query, cancellationToken), r => r.OrderCount);
        }

        return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen Trendyol tool'u."));
    }

    private static object CompactTrendyolProduct(TrendyolApprovedProduct product) => new
    {
        contentId = product.ContentId,
        productMainId = product.ProductMainId,
        title = product.Title,
        brand = product.Brand?.Name,
        category = product.Category?.Name,
        lastModifiedDate = MarketplaceCustomerAggregator.FromUnixMilliseconds(product.LastModifiedDate),
        variants = product.Variants.Select(variant => new
        {
            barcode = variant.Barcode,
            stockCode = variant.StockCode,
            quantity = variant.Stock?.Quantity,
            salePrice = variant.Price?.SalePrice,
            listPrice = variant.Price?.ListPrice,
            commission = variant.Commission,
            vatRate = variant.VatRate,
            isOnSale = variant.IsOnSale,
            isLocked = variant.IsLocked,
            lockReason = NullIfBlank(variant.LockReason),
            isArchived = variant.IsArchived,
            isBlacklisted = variant.IsBlacklisted,
            hasViolation = variant.HasViolation,
            createdDate = MarketplaceCustomerAggregator.FromUnixMilliseconds(variant.SellerCreatedDate),
            productUrl = variant.ProductUrl
        }).ToList()
    };
}
