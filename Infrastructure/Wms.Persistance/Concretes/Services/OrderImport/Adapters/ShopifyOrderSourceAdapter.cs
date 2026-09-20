using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Enums;

namespace Wms.Persistance.Concretes.Services.OrderImport.Adapters
{
    /// <summary>
    /// Shopify Admin GraphQL sipariş listesini WMS aktarım modeline çevirir. Cursor sayfalamalıdır ve
    /// sorgu maliyeti nedeniyle sayfa başına en fazla 10 sipariş döner.
    /// </summary>
    public sealed class ShopifyOrderSourceAdapter : IWmsOrderSourceAdapter
    {
        private const int PageSize = 10;
        private readonly IShopifyService _shopifyService;

        public ShopifyOrderSourceAdapter(IShopifyService shopifyService)
        {
            _shopifyService = shopifyService;
        }

        public string ProviderCode => "shopify";

        public TimeSpan MaxWindow => TimeSpan.FromDays(30);

        public async Task<WmsOrderSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, WmsOrderSourceCursor cursor, CancellationToken cancellationToken = default)
        {
            var page = await _shopifyService.GetOrderListAsync(companyId, new ShopifyOrderListQuery(windowStart, windowEnd, Limit: PageSize, After: cursor.Token), cancellationToken);
            var orders = (page?.Orders ?? []).Select(Map).ToList();
            var hasMore = page is { HasNextPage: true, EndCursor: not null } && orders.Count > 0;

            return new WmsOrderSourcePage(orders, hasMore, new WmsOrderSourceCursor(cursor.Page + 1, page?.EndCursor));
        }

        public async Task<IReadOnlyList<WmsOrderImportRequest>> FetchByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        {
            var order = await _shopifyService.GetOrdersAsync(companyId, new ShopifyOrderQuery(OrderId: orderNumber), cancellationToken);
            return order is null ? [] : [Map(order)];
        }

        internal static WmsOrderImportRequest Map(ShopifyOrder order)
        {
            var id = order.Id ?? string.Empty;
            var key = ExtractNumericId(id) ?? id;
            var documentNumber = WmsImportText.FirstNonEmpty(order.Name, order.Number?.ToString(System.Globalization.CultureInfo.InvariantCulture), key) ?? key;
            var isCancelled = !string.IsNullOrWhiteSpace(order.CancelledAt);
            var tracking = order.Fulfillments?.SelectMany(f => f.TrackingInfo ?? []).FirstOrDefault();
            var shippedDate = order.Fulfillments?.Select(f => WmsImportText.ParseDate(f.CreatedAt)).FirstOrDefault(d => d.HasValue);

            var customer = new WmsImportCustomer(
                ExternalCustomerId: ExtractNumericId(order.Customer?.Id) ?? order.Customer?.Id,
                FirstName: order.Customer?.FirstName ?? order.ShippingAddress?.FirstName,
                LastName: order.Customer?.LastName ?? order.ShippingAddress?.LastName,
                FullName: order.Customer?.DisplayName ?? order.ShippingAddress?.Name,
                Email: order.Email ?? order.Customer?.DefaultEmailAddress?.EmailAddress ?? order.Customer?.Email,
                Phone: order.Phone ?? order.Customer?.Phone ?? order.ShippingAddress?.Phone)
            {
                AcceptsMarketing = order.Customer?.DefaultEmailAddress?.MarketingState is null ? null
                    : string.Equals(order.Customer.DefaultEmailAddress.MarketingState, "SUBSCRIBED", StringComparison.OrdinalIgnoreCase)
            };

            var lines = (order.LineItems?.Edges ?? [])
                .Select(e => e.Node)
                .Where(node => node is not null)
                .Select(node =>
                {
                    var item = node!;
                    var original = WmsImportText.ParseDecimal(item.OriginalUnitPriceSet?.ShopMoney?.Amount);
                    var discounted = item.DiscountedUnitPriceSet?.ShopMoney?.Amount is null ? original : WmsImportText.ParseDecimal(item.DiscountedUnitPriceSet.ShopMoney.Amount);
                    var quantity = Math.Max(1, item.Quantity ?? 1);
                    var (color, size) = SplitVariantTitle(item.VariantTitle ?? item.Variant?.Title);

                    return new WmsImportLine(
                        ExternalLineId: ExtractNumericId(item.Id) ?? item.Id,
                        Barcode: item.Variant?.Barcode,
                        StockCode: WmsImportText.FirstNonEmpty(item.Sku, item.Variant?.Sku),
                        ProductName: WmsImportText.FirstNonEmpty(item.Title, item.Name),
                        Quantity: quantity,
                        UnitPriceGross: original,
                        VatRate: 0m)
                    {
                        ExternalProductId = ExtractNumericId(item.Variant?.Id) ?? item.Variant?.Id,
                        ColorName = color,
                        SizeName = size,
                        Description = item.VariantTitle,
                        UnitDiscount = Math.Max(0m, original - discounted),
                        SourceStatus = isCancelled ? "CANCELLED" : order.DisplayFulfillmentStatus,
                        CancelledQuantity = isCancelled ? quantity : 0,
                        CurrencyCode = item.OriginalUnitPriceSet?.ShopMoney?.CurrencyCode ?? order.CurrencyCode
                    };
                }).ToList();

            return new WmsOrderImportRequest(
                SourceProvider: "shopify",
                CompanyExtensionId: null,
                SyncSource: (byte)WmsSyncSource.Service,
                SourceOrderKey: key,
                DocumentNumber: documentNumber,
                OrderDate: WmsImportText.ParseDate(order.CreatedAt ?? order.ProcessedAt) ?? DateTime.UtcNow,
                Customer: customer,
                Lines: lines)
            {
                ExternalOrderId = id,
                SourceStatus = isCancelled ? "CANCELLED" : order.DisplayFulfillmentStatus,
                SourceLastModifiedDate = WmsImportText.ParseDate(order.UpdatedAt),
                CurrencyCode = order.CurrencyCode ?? order.TotalPriceSet?.ShopMoney?.CurrencyCode ?? WmsDefaults.LocalCurrencyCode,
                SourcePaymentMethod = order.DisplayFinancialStatus,
                CustomerNote = order.Note,
                ShippingAddress = MapAddress(order.ShippingAddress),
                BillingAddress = MapAddress(order.BillingAddress),
                ShippingFee = WmsImportText.ParseDecimal(order.TotalShippingPriceSet?.ShopMoney?.Amount),
                Cargo = tracking is null ? null : new WmsImportCargo(tracking.Company, tracking.Number, tracking.Url) { ShippedDate = shippedDate },
                RawPayload = WmsOrderSourceJson.Serialize(order)
            };
        }

        private static WmsImportAddress? MapAddress(ShopifyAddress? address)
        {
            if (address is null)
                return null;

            var line = string.Join(" ", new[] { address.Address1, address.Address2 }.Where(p => !string.IsNullOrWhiteSpace(p)));
            return new WmsImportAddress(line.Length == 0 ? "-" : line, address.FirstName, address.LastName, address.Name, address.Phone)
            {
                CountryCode = address.CountryCodeV2,
                StateName = address.Province,
                // Shopify'da Türkiye için "province" il, "city" ilçe olarak doldurulur.
                CityName = string.Equals(address.CountryCodeV2, "TR", StringComparison.OrdinalIgnoreCase) ? address.Province ?? address.City : address.City,
                DistrictName = string.Equals(address.CountryCodeV2, "TR", StringComparison.OrdinalIgnoreCase) ? address.City : null,
                PostalCode = address.Zip
            };
        }

        /// <summary>Shopify varyant başlığı "Renk / Beden" biçimindeyse ayrıştırır; aksi halde ikisi de boş kalır.</summary>
        private static (string? Color, string? Size) SplitVariantTitle(string? variantTitle)
        {
            if (string.IsNullOrWhiteSpace(variantTitle))
                return (null, null);

            var parts = variantTitle.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return parts.Length == 2 ? (parts[0], parts[1]) : (null, null);
        }

        /// <summary>"gid://shopify/Order/123" → "123".</summary>
        private static string? ExtractNumericId(string? gid)
        {
            if (string.IsNullOrWhiteSpace(gid))
                return null;

            var slash = gid.LastIndexOf('/');
            var tail = slash >= 0 ? gid[(slash + 1)..] : gid;
            var question = tail.IndexOf('?');
            if (question >= 0)
                tail = tail[..question];

            return tail.Length > 0 && tail.All(char.IsDigit) ? tail : null;
        }
    }
}
