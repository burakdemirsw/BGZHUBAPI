using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Shopify satış özeti (<c>shopify_get_sales_summary</c>): dönemin bütün siparişleri sayfa sayfa okunup toplanır
/// (<see cref="IkasSalesTotals"/>'ın Shopify karşılığı).
/// </summary>
public partial class MarketplaceToolRouter
{
    private sealed record ShopifyDateRangeArgs(DateTime? StartDate = null, DateTime? EndDate = null);

    private async Task<ShopifySalesSummary> GetShopifySalesSummaryAsync(Guid companyId, ShopifyDateRangeArgs args, CancellationToken cancellationToken)
    {
        if (args.StartDate is null || args.EndDate is null)
            throw AppErrors.ShopifyInvalidRequest("Satış özeti için startDate ve endDate zorunludur.");

        var start = args.StartDate.Value;
        var end = ExtraInclusiveEnd(args.EndDate)!.Value;
        if (start > end)
            throw AppErrors.ShopifyInvalidRequest("startDate, endDate değerinden büyük olamaz.");

        var totals = new ShopifySalesTotals();
        var scan = await _shopifyChatService.ScanSalesOrdersAsync(companyId, start, end, totals.Add, cancellationToken);
        return totals.ToSummary(start, end, scan.IncompleteReason);
    }

    /// <summary>Satış özetinin sayaçları: siparişler sayfa sayfa eklenir, bellekte tutulmaz; iki sayfada görünen sipariş bir kez sayılır.</summary>
    private sealed class ShopifySalesTotals
    {
        private const string Unspecified = "Belirtilmemiş";
        private const int MaxUnfulfilledOrderNumbers = 100;
        private const int MaxCoupons = 20;
        private const int MaxTags = 30;

        private static readonly HashSet<string> PaidStatuses = new(StringComparer.OrdinalIgnoreCase) { "PAID", "PARTIALLY_REFUNDED" };
        private static readonly HashSet<string> AwaitingStatuses = new(StringComparer.OrdinalIgnoreCase) { "PENDING", "AUTHORIZED", "PARTIALLY_PAID" };
        private static readonly HashSet<string> ClosedStatuses = new(StringComparer.OrdinalIgnoreCase) { "REFUNDED", "VOIDED", "EXPIRED" };
        private static readonly HashSet<string> UnfulfilledStatuses = new(StringComparer.OrdinalIgnoreCase) { "UNFULFILLED", "PARTIALLY_FULFILLED", "ON_HOLD", "IN_PROGRESS", "OPEN", "PENDING_FULFILLMENT", "SCHEDULED" };

        // Shopify siparişin geldiği yeri kısa kodla yazar; bilinmeyen kod (çoğu bir uygulamanın numarasıdır) olduğu gibi kalır.
        private static readonly Dictionary<string, string> SalesChannelNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["web"] = "Online mağaza",
            ["pos"] = "Mağaza (POS)",
            ["shopify_draft_order"] = "Taslak sipariş (panelden)",
            ["iphone"] = "Shopify mobil (iPhone)",
            ["android"] = "Shopify mobil (Android)"
        };

        private readonly HashSet<string> _orderIds = new(StringComparer.Ordinal);
        private readonly List<string> _currencies = [];
        private readonly List<string> _unfulfilledOrderNumbers = [];
        private readonly Dictionary<string, IkasGroupTotal> _byFinancialStatus = [];
        private readonly Dictionary<string, IkasGroupTotal> _byFulfillmentStatus = [];
        private readonly Dictionary<string, IkasGroupTotal> _bySalesChannel = [];
        private readonly Dictionary<string, IkasGroupTotal> _byPaymentMethod = [];
        private readonly Dictionary<string, IkasGroupTotal> _byShippingMethod = [];
        private readonly Dictionary<string, IkasGroupTotal> _byCoupon = [];
        private readonly Dictionary<string, IkasGroupTotal> _byTag = [];
        private readonly Dictionary<string, IkasProductTotal> _products = [];
        private int _orderCount;
        private int _testOrderCount;
        private decimal _grossTotal;
        private int _netOrderCount;
        private decimal _netTotal;
        private decimal _netTotalAfterRefunds;
        private decimal _shippingFeeTotal;
        private decimal _taxTotal;
        private int _awaitingPaymentCount;
        private decimal _awaitingPaymentTotal;
        private int _closedCount;
        private decimal _closedTotal;
        private int _unfulfilledPaidCount;

        public void Add(IReadOnlyList<ShopifySalesOrder> orders)
        {
            foreach (var order in orders)
            {
                if (!_orderIds.Add(order.Id))
                    continue;

                // Deneme siparişleri (Shopify'ın test ödemesi) satış değildir.
                if (order.IsTest)
                {
                    _testOrderCount++;
                    continue;
                }

                var total = order.Total;
                _orderCount++;
                _grossTotal += total;
                if (NullIfBlank(order.Currency) is { } currency && !_currencies.Contains(currency))
                    _currencies.Add(currency);

                AddToGroup(_byFinancialStatus, order.FinancialStatus, total);
                AddToGroup(_byFulfillmentStatus, order.IsCancelled ? "CANCELLED" : order.FulfillmentStatus, total);
                AddToGroup(_bySalesChannel, ChannelName(order.SalesChannel), total);
                AddToGroup(_byShippingMethod, order.ShippingMethod, total);
                foreach (var coupon in order.DiscountCodes.Distinct(StringComparer.OrdinalIgnoreCase))
                    AddToGroup(_byCoupon, coupon, total);
                foreach (var tag in order.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
                    AddToGroup(_byTag, tag, total);

                // Birden çok yöntemle ödenen sipariş (ör. hediye kartı + kart) her yöntemde bir kez sayılır.
                var methods = order.PaymentMethods.Where(method => !string.IsNullOrWhiteSpace(method)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (methods.Count == 0)
                    AddToGroup(_byPaymentMethod, null, total);
                foreach (var method in methods)
                    AddToGroup(_byPaymentMethod, method, total);

                var status = order.FinancialStatus?.Trim() ?? string.Empty;
                if (order.IsCancelled || ClosedStatuses.Contains(status))
                {
                    _closedCount++;
                    _closedTotal += total;
                    continue;
                }

                // Ödemesi gelmemiş sipariş (kapıda ödeme, havale bekleyen) ciroya girmez, ayrı toplanır.
                if (!PaidStatuses.Contains(status))
                {
                    _awaitingPaymentCount++;
                    _awaitingPaymentTotal += total;
                    continue;
                }

                _netOrderCount++;
                _netTotal += total;
                _netTotalAfterRefunds += order.CurrentTotal;
                _shippingFeeTotal += order.ShippingTotal;
                _taxTotal += order.TaxTotal;
                AddProducts(order);

                if (UnfulfilledStatuses.Contains(order.FulfillmentStatus?.Trim() ?? string.Empty))
                {
                    _unfulfilledPaidCount++;
                    if (NullIfBlank(order.Name) is { } name && _unfulfilledOrderNumbers.Count < MaxUnfulfilledOrderNumbers)
                        _unfulfilledOrderNumbers.Add(name);
                }
            }
        }

        public ShopifySalesSummary ToSummary(DateTime start, DateTime end, string? incompleteReason) => new(
            start,
            end,
            incompleteReason,
            _orderCount,
            _testOrderCount,
            _grossTotal,
            _netOrderCount,
            _netTotal,
            _netTotalAfterRefunds,
            _shippingFeeTotal,
            _taxTotal,
            _netOrderCount == 0 ? 0m : Math.Round(_netTotal / _netOrderCount, 2, MidpointRounding.AwayFromZero),
            _awaitingPaymentCount,
            _awaitingPaymentTotal,
            _closedCount,
            _closedTotal,
            [.. _currencies],
            ToGroups(_byFinancialStatus),
            ToGroups(_byFulfillmentStatus),
            ToGroups(_bySalesChannel),
            ToGroups(_byPaymentMethod),
            ToGroups(_byShippingMethod),
            [.. ToGroups(_byCoupon).Take(MaxCoupons)],
            [.. ToGroups(_byTag).Take(MaxTags)],
            _unfulfilledPaidCount,
            [.. _unfulfilledOrderNumbers],
            [.. _products.Values
                .OrderByDescending(product => product.Quantity)
                .Take(10)
                .Select(product => new IkasTopProduct(product.Name, product.Sku, product.Quantity, product.OrderCount))],
            "Tutarlar siparişin ilk toplamıdır (kargo ve vergi dahil). Deneme (test) siparişleri hiçbir sayıya girmez, testOrderCount'ta "
            + "ayrıca verilir. Net ciro ödemesi alınmış siparişlerdir (PAID, PARTIALLY_REFUNDED); iptal edilenler ve tamamı iade edilen, "
            + "ödemesi iptal edilen ya da süresi dolanlar (REFUNDED, VOIDED, EXPIRED) closedCount / closedTotal'dadır. netTotalAfterRefunds "
            + "aynı siparişlerin iadeler ve düzenlemelerden sonraki toplamıdır. Ödemesi bekleyen (PENDING, AUTHORIZED, PARTIALLY_PAID; kapıda "
            + "ödeme ve havale dahil) siparişler ciroya girmez, awaitingPaymentCount / awaitingPaymentTotal'da verilir; varsa cevapta ayrıca "
            + "söyle. shippingFeeTotal ve taxTotal net siparişlerin kargo ücreti ve vergi toplamıdır. byPaymentMethod Shopify'daki ödeme "
            + "yolunun adıdır (manual: elle işaretlenen ödeme, ör. havale; Cash on Delivery: kapıda ödeme); birden çok yolla ödenen sipariş her "
            + $"birinde sayılır. byCoupon en çok kullanılan {MaxCoupons} indirim kodu, byTag en çok {MaxTags} sipariş etiketidir; birden çok "
            + "kodlu / etiketli sipariş her birinde sayılır. unfulfilledPaidCount ödemesi alınmış ama kargoya verilmemiş (ya da kısmen verilmiş) "
            + $"siparişlerdir, unfulfilledPaidOrderNumbers en çok {MaxUnfulfilledOrderNumbers}'ünün numarasıdır. En çok satanlar net "
            + $"siparişlerin iade sonrası kalan adetleridir; sipariş başına ilk 10 satır sayılır. Siparişlerin listesi istenirse "
            + $"{ShopifyGetOrderListTool}'u kullan. Birden çok para birimi varsa toplamlar karışıktır, bunu belirt. incompleteReason doluysa "
            + "dönemin bütün siparişleri okunamamıştır; toplamların eksik olduğunu söyle.");

        private void AddProducts(ShopifySalesOrder order)
        {
            var countedInOrder = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in order.Lines.Where(line => line.Quantity > 0))
            {
                var sku = NullIfBlank(line.Sku);
                var key = sku ?? line.Name ?? string.Empty;
                if (!_products.TryGetValue(key, out var product))
                    _products[key] = product = new IkasProductTotal(line.Name, sku);

                product.Quantity += line.Quantity;
                if (countedInOrder.Add(key))
                    product.OrderCount++;
            }
        }

        private static string? ChannelName(string? code)
            => NullIfBlank(code) is { } value ? SalesChannelNames.GetValueOrDefault(value, value) : null;

        private static void AddToGroup(Dictionary<string, IkasGroupTotal> groups, string? name, decimal total)
        {
            var key = NullIfBlank(name) ?? Unspecified;
            groups.TryGetValue(key, out var group);
            groups[key] = new IkasGroupTotal(group.Count + 1, group.Total + total);
        }

        private static List<IkasSummaryGroup> ToGroups(Dictionary<string, IkasGroupTotal> groups)
            => [.. groups.Select(group => new IkasSummaryGroup(group.Key, group.Value.Count, group.Value.Total)).OrderByDescending(group => group.Count)];
    }

    private sealed record ShopifySalesSummary(
        DateTime StartDate,
        DateTime EndDate,
        string? IncompleteReason,
        int OrderCount,
        int TestOrderCount,
        decimal GrossTotal,
        int NetOrderCount,
        decimal NetTotal,
        decimal NetTotalAfterRefunds,
        decimal ShippingFeeTotal,
        decimal TaxTotal,
        decimal AverageBasket,
        int AwaitingPaymentCount,
        decimal AwaitingPaymentTotal,
        int ClosedCount,
        decimal ClosedTotal,
        List<string> Currencies,
        List<IkasSummaryGroup> ByFinancialStatus,
        List<IkasSummaryGroup> ByFulfillmentStatus,
        List<IkasSummaryGroup> BySalesChannel,
        List<IkasSummaryGroup> ByPaymentMethod,
        List<IkasSummaryGroup> ByShippingMethod,
        List<IkasSummaryGroup> ByCoupon,
        List<IkasSummaryGroup> ByTag,
        int UnfulfilledPaidCount,
        List<string> UnfulfilledPaidOrderNumbers,
        List<IkasTopProduct> TopProducts,
        string Note);
}
