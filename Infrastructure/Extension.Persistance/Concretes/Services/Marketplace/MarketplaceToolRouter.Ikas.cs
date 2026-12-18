using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için İkas ek tool'ları: satış özeti, müşteriler, depolar, güncellenen ürünler, stok / fiyat değiştirme,
/// siparişi kargoya verme ve paket durumu.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string IkasCredentialHint = "Gerekli ayarlar: store_name, api_key, api_secret. Opsiyonel: api_version.";
    private const string IkasGetSalesSummaryTool = "ikas_get_sales_summary";
    private const string IkasGetCustomersTool = "ikas_get_customers";
    private const string IkasGetStockLocationsTool = "ikas_get_stock_locations";
    private const string IkasGetProductsByDateTool = "ikas_get_products_by_date";
    private const string IkasUpdateStocksTool = "ikas_update_stocks";
    private const string IkasUpdatePricesTool = "ikas_update_prices";
    private const string IkasFulfillOrderTool = "ikas_fulfill_order";
    private const string IkasUpdatePackageStatusTool = "ikas_update_package_status";

    private const int IkasSummaryPageSize = 200;

    /// <summary>Sipariş okuyan araçların ortak kuralı: dönemin uzunluğuna sınır yok, istekler sırasını bekler (<see cref="IkasOrderRange"/>).</summary>
    private const string IkasLongPeriodRule =
        "Dönemin uzunluğuna sınır yok; uzun dönemi (ör. bir yıl) parçalara bölmeden iste. İstekler İkas'ın istek sınırına uyularak sırayla "
        + "gider, uzun dönemde birkaç dakika sürebilir; kullanıcıya dönemi kısaltmasını önerme.";

    /// <summary>
    /// listOrder'ın orderPackageStatus filtresinde kullanılabilen kodlar (ikas Admin API).
    /// </summary>
    private static readonly List<string> IkasOrderPackageStatusCodes =
    [
        "UNFULFILLED", "PARTIALLY_FULFILLED", "READY_FOR_SHIPMENT", "PARTIALLY_READY_FOR_SHIPMENT", "READY_FOR_PICK_UP",
        "FULFILLED", "DELIVERED", "PARTIALLY_DELIVERED", "UNABLE_TO_DELIVER", "CANCEL_REQUESTED", "CANCEL_REJECTED",
        "CANCELLED", "PARTIALLY_CANCELLED", "REFUND_REQUESTED", "REFUND_REQUEST_ACCEPTED", "REFUND_REJECTED", "REFUNDED",
        "PARTIALLY_REFUNDED", "RETURN_PARCEL_WAITING", "RETURN_IN_TRANSIT", "RETURN_DELIVERED", "RETURN_REJECTED", "PLANNED",
        "WAITING_FOR_PACKAGING"
    ];

    private sealed record IkasDateRangeArgs(DateTime? StartDate = null, DateTime? EndDate = null);

    private static OpenAiPropertyDefinition BuildIkasStatusFilter<TEnum>(string description) where TEnum : struct, Enum =>
        BuildIkasStatusFilter(description, [.. Enum.GetNames<TEnum>()]);

    private static OpenAiPropertyDefinition BuildIkasStatusFilter(string description, List<string> codes) =>
        new() { Type = "array", Description = description, Items = new() { Type = "string", Enum = codes } };

    private ProviderToolSet CreateIkasToolSet() =>
        new("ikas",
        [
            BuildTool(IkasGetSalesSummaryTool,
                "İkas'ta verilen tarih aralığının satış özeti: sipariş adedi, brüt ciro, ödemesi alınmış siparişlerin net cirosu (iptal / iade "
                + "hariç; ödemesi bekleyenler ayrı), ortalama sepet; sipariş, "
                + "gönderim ve ödeme durumuna, satış kanalına, ödeme tipine (kapıda ödeme, havale…), kargo yöntemine, depoya, kupon koduna, "
                + "sipariş etiketine (ikas panelindeki etiket, örn. Değişim), fatura durumuna (faturalı / faturasız) göre dağılım ve faturasız siparişlerin numaraları; iadeler düşülmüş net ciro, kargo "
                + "ücreti ve KDV toplamı; en çok satan 10 ürün (adet). \"Bu ay ne kadar sattık\", \"en çok satan ürünler\", \"faturası "
                + "kesilmemiş kaç sipariş var\", \"kaç sipariş kapıda ödemeli\", \"hangi kupon ne kadar kullanıldı\" gibi sorularda kullan. "
                + "Dönemin bütün siparişleri okunur, sonuç eksik kalmaz; dönemi tek çağrıda iste. "
                + IkasLongPeriodRule,
                IkasCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (zorunlu, örn. 2026-12-01)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (zorunlu); yalnız gün verilirse o gün dahil." }
                },
                ["startDate", "endDate"]),
            BuildTool(IkasGetCustomersTool,
                "İkas müşterilerini arar: ad, e-posta, telefon, sipariş adedi, toplam harcama, ilk / son sipariş tarihi. \"Bu müşteri kaç "
                + "sipariş vermiş\" gibi sorularda kullan. Ad ile aramak için search kullan; filtre verilmezse müşteriler sayfalı listelenir.",
                IkasCredentialHint,
                new()
                {
                    ["search"] = new() { Type = "string", Description = "Ad, soyad, e-posta veya telefonda serbest arama." },
                    ["email"] = new() { Type = "string", Description = "E-posta adresi (tam eşleşme)." },
                    ["phone"] = new() { Type = "string", Description = "Telefon (tam eşleşme, örn. +905xxxxxxxxx)." },
                    ["customerId"] = new() { Type = "string", Description = "İkas müşteri ID'si." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 20, en fazla 100." }
                }),
            BuildTool(IkasGetStockLocationsTool,
                "İkas'taki depo / mağazaları (ad, ID) listeler. Stok güncellerken birden çok depo varsa hangisi olduğunu sormak için kullan.",
                IkasCredentialHint,
                new()),
            BuildTool(IkasGetProductsByDateTool,
                "İkas'ta tarih aralığında güncellenen ürünleri (en yeni önce) listeler: ad, marka, stok, fiyat aralığı. \"Bugün değişen ürünler\" "
                + "gibi sorularda kullan.",
                IkasCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Güncellenme tarihi başlangıcı (zorunlu)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Güncellenme tarihi bitişi (opsiyonel); yalnız gün verilirse o gün dahil." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["limit"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50, en fazla 100." }
                },
                ["startDate"]),
            BuildTool(IkasUpdateStocksTool,
                "İkas'ta varyantların stoğunu değiştirir (tek seferde en fazla 20 varyant). quantity eklenecek miktar değil, depodaki yeni "
                + "toplam stoktur. Bu bir yazma işlemidir ve sitedeki satılabilir stoğu değiştirir: önce ikas_get_stocks ile mevcut stoğu "
                + "göster; birden çok depo varsa hangisi olduğunu kullanıcıya sor. " + ApprovalFlowRule
                + " isAccepted=false ise değişikliğin yazılmadığını söyle.",
                IkasCredentialHint,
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
                                ["quantity"] = new() { Type = "number", Description = "Depodaki yeni toplam stok (0 veya üzeri)." },
                                ["stockLocationId"] = new() { Type = "string", Description = "Depo ID'si (ikas_get_stock_locations); tek depo varsa boş bırak." }
                            },
                            Required = ["code", "quantity"]
                        }
                    },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["items"]),
            BuildTool(IkasUpdatePricesTool,
                "İkas'ta varyantların satış ve / veya indirimli fiyatını değiştirir (tek seferde en fazla 20 varyant, varsayılan fiyat listesi). "
                + "Verilmeyen fiyat mevcut değerinde kalır; indirimi kaldırmak için removeDiscount=true ver. Bu bir yazma işlemidir ve sitedeki "
                + "satış fiyatını değiştirir: önce ikas_get_products ile mevcut fiyatı göster. " + ApprovalFlowRule
                + " Ürünün bütün bedenleri / renkleri değişecekse her varyantı ayrı satır olarak gönder.",
                IkasCredentialHint,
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
                                ["sellPrice"] = new() { Type = "number", Description = "Yeni satış fiyatı (opsiyonel)." },
                                ["discountPrice"] = new() { Type = "number", Description = "Yeni indirimli fiyat (opsiyonel); satış fiyatından küçük olmalı." },
                                ["removeDiscount"] = new() { Type = "boolean", Description = "true ise indirimli fiyat kaldırılır." }
                            },
                            Required = ["code"]
                        }
                    },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["items"]),
            BuildTool(IkasFulfillOrderTool,
                "İkas siparişinin gönderilmeyi bekleyen bütün ürünlerini kargoya verildi yapar; istenirse kargo firması ve takip bilgisini yazar, "
                + "müşteriye bildirim gönderir. Bu bir yazma işlemidir ve müşterinin gördüğü sipariş durumunu değiştirir: önce siparişi göster "
                + "(ödemesi PAID değilse kullanıcıyı uyar). " + ApprovalFlowRule
                + " Paketi zaten oluşturulmuş siparişte ikas_update_package_status kullan.",
                IkasCredentialHint,
                new()
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." },
                    ["cargoCompany"] = new() { Type = "string", Description = "Kargo firması (opsiyonel)." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel)." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel)." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise müşteriye bildirim gider. Varsayılan false." },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["orderNumber"]),
            BuildTool(IkasUpdatePackageStatusTool,
                "İkas siparişinin var olan paketinin durumunu (kargoya hazır, kargoya verildi, teslim edildi, teslim edilemedi) ve kargo takip "
                + "bilgisini değiştirir. Bu bir yazma işlemidir ve müşterinin gördüğü durumu değiştirir: önce siparişi göster. "
                + ApprovalFlowRule + " İptal ve iade bu araçla yapılamaz.",
                IkasCredentialHint,
                new()
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." },
                    ["status"] = new() { Type = "string", Enum = ["READY_FOR_SHIPMENT", "FULFILLED", "DELIVERED", "UNABLE_TO_DELIVER"], Description = "Yeni paket durumu (zorunlu)." },
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası; siparişte birden çok paket varsa zorunlu." },
                    ["cargoCompany"] = new() { Type = "string", Description = "Kargo firması (opsiyonel)." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel)." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel)." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise takip bilgisiyle birlikte müşteriye bildirim gider. Varsayılan false." },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["orderNumber", "status"])
        ],
        ExecuteIkasExtraToolAsync);

    private Task<MarketplaceToolResult> ExecuteIkasExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "ikas";

        if (toolName.Equals(IkasGetSalesSummaryTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<IkasDateRangeArgs>(payload) ?? new IkasDateRangeArgs();
            return ExecuteTypedAsync(provider, IkasGetSalesSummaryTool,
                () => GetIkasSalesSummaryAsync(companyId, args, cancellationToken), r => r.OrderCount, modelData: r => r);
        }

        if (toolName.Equals(IkasGetCustomersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IkasCustomerQuery>(payload) ?? new IkasCustomerQuery();
            return ExecuteTypedAsync(provider, IkasGetCustomersTool,
                () => GetIkasCustomerListAsync(companyId, query with { Limit = ExtraClampPageSize(query.Limit, 20, 100) }, cancellationToken),
                r => r.Customers.Count);
        }

        if (toolName.Equals(IkasGetStockLocationsTool, StringComparison.OrdinalIgnoreCase))
            return ExecuteTypedAsync(provider, IkasGetStockLocationsTool,
                () => _ikasService.GetStockLocationsAsync(companyId, cancellationToken), r => r.Count);

        if (toolName.Equals(IkasGetProductsByDateTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<IkasProductsByDateQuery>(payload) ?? new IkasProductsByDateQuery();
            query = query with { EndDate = ExtraInclusiveEnd(query.EndDate), Limit = ExtraClampPageSize(query.Limit, 50, MarketplaceListReader.MaxRecords) };
            return ExecuteTypedAsync(provider, IkasGetProductsByDateTool,
                () => GetIkasProductListAsync(companyId, query, cancellationToken), r => r.Products.Count);
        }

        if (toolName.Equals(IkasUpdateStocksTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<IkasStockChangeRequest>(payload) ?? new IkasStockChangeRequest();
            return ExecuteTypedAsync(provider, IkasUpdateStocksTool,
                () => _ikasService.ChangeVariantStocksAsync(companyId, request, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(IkasUpdatePricesTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<IkasPriceChangeRequest>(payload) ?? new IkasPriceChangeRequest();
            return ExecuteTypedAsync(provider, IkasUpdatePricesTool,
                () => _ikasService.ChangeVariantPricesAsync(companyId, request, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(IkasFulfillOrderTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<IkasFulfillOrderRequest>(payload) ?? new IkasFulfillOrderRequest();
            return ExecuteTypedAsync(provider, IkasFulfillOrderTool,
                () => _ikasService.FulfillOrderAsync(companyId, request, cancellationToken), r => r.Packages.Count);
        }

        if (toolName.Equals(IkasUpdatePackageStatusTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<IkasUpdatePackageStatusRequest>(payload) ?? new IkasUpdatePackageStatusRequest();
            return ExecuteTypedAsync(provider, IkasUpdatePackageStatusTool,
                () => _ikasService.UpdatePackageStatusAsync(companyId, request, cancellationToken), r => r.Packages.Count);
        }

        return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen İkas tool'u."));
    }

    private async Task<IkasSalesSummary> GetIkasSalesSummaryAsync(Guid companyId, IkasDateRangeArgs args, CancellationToken cancellationToken)
    {
        if (args.StartDate is null || args.EndDate is null)
            throw AppErrors.IkasSummaryDateRangeRequired;

        var start = args.StartDate.Value;
        var end = ExtraInclusiveEnd(args.EndDate)!.Value;
        if (start > end)
            throw AppErrors.IkasInvalidDateRange;

        var totals = new IkasSalesTotals(await TryGetIkasOrderTagsAsync(companyId, cancellationToken));

        // Dönemin uzunluğuna sınır yok: parçalar ve sayfalar sırayla okunur, her istek mağazanın istek sınırında sırasını bekler.
        foreach (var (partStart, partEnd) in IkasOrderRange.Split(start, end))
        {
            var query = new IkasOrderQuery(StartDate: partStart, EndDate: partEnd, Limit: IkasSummaryPageSize);
            for (var page = 1; ; page++)
            {
                var batch = await _ikasService.GetOrdersAsync(companyId, query with { Page = page }, cancellationToken);
                totals.Add(batch.Orders);

                if (!batch.HasNext || batch.Orders.Count == 0)
                    break;
            }
        }

        return totals.ToSummary(start, end);
    }

    /// <summary>
    /// Satış özetinin sayaçları: siparişler sayfa sayfa eklenir, bellekte tutulmaz. Okuma sürerken gelen yeni sipariş sayfaları
    /// kaydırabilir; iki sayfada görünen sipariş bir kez sayılır.
    /// </summary>
    private sealed class IkasSalesTotals(IkasOrderTagNames? tags)
    {
        private const string Unspecified = "Belirtilmemiş";
        private const string Invoiced = "Faturalı";
        private const string NotInvoicedWaiting = "Faturasız: kargoya verilmemiş";
        private const string NotInvoicedShipped = "Faturasız: kargoya verilmiş";
        private const string NotInvoicedClosed = "Faturasız: taslak, iptal, iade ya da ödemesi başarısız";
        private const int MaxNotInvoicedOrderNumbers = 100;
        private const int MaxCoupons = 20;
        private const int MaxTags = 30;

        // Paketi kargoya verilmiş (ya da teslim edilmiş, iadesi açılmış) sipariş. Fatura çoğu mağazada kargoya verilince kesilir;
        // listede olmayan (yeni) kod kargoya verilmemiş sayılır.
        private static readonly HashSet<string> ShippedPackageStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "FULFILLED", "PARTIALLY_FULFILLED", "DELIVERED", "PARTIALLY_DELIVERED", "UNABLE_TO_DELIVER", "READY_FOR_PICK_UP",
            "REFUND_REQUESTED", "REFUND_REQUEST_ACCEPTED", "REFUND_REJECTED", "PARTIALLY_REFUNDED", "RETURN_PARCEL_WAITING",
            "RETURN_IN_TRANSIT", "RETURN_DELIVERED", "RETURN_REJECTED"
        };

        private readonly HashSet<string> _orderIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, IkasGroupTotal> _byInvoice = [];
        private readonly List<string> _notInvoicedOrderNumbers = [];
        private readonly List<string> _shippedNotInvoicedOrderNumbers = [];
        private readonly List<string> _currencies = [];
        private readonly Dictionary<string, IkasGroupTotal> _byStatus = [];
        private readonly Dictionary<string, IkasGroupTotal> _byPackageStatus = [];
        private readonly Dictionary<string, IkasGroupTotal> _byPaymentStatus = [];
        private readonly Dictionary<string, IkasGroupTotal> _bySalesChannel = [];
        private readonly Dictionary<string, IkasGroupTotal> _byPaymentMethod = [];
        private readonly Dictionary<string, IkasGroupTotal> _byShippingMethod = [];
        private readonly Dictionary<string, IkasGroupTotal> _byStockLocation = [];
        private readonly Dictionary<string, IkasGroupTotal> _byCoupon = [];
        private readonly Dictionary<string, IkasGroupTotal> _byTag = [];
        private readonly Dictionary<string, IkasProductTotal> _products = [];
        private int _orderCount;
        private decimal _grossTotal;
        private int _netOrderCount;
        private decimal _netTotal;
        private decimal _netTotalAfterRefunds;
        private decimal _shippingFeeTotal;
        private decimal _taxTotal;
        private int _awaitingPaymentCount;
        private decimal _awaitingPaymentTotal;

        public void Add(IEnumerable<IkasOrder> orders)
        {
            foreach (var order in orders)
            {
                if (!string.IsNullOrEmpty(order.Id) && !_orderIds.Add(order.Id))
                    continue;

                var total = order.TotalFinalPrice ?? order.TotalPrice ?? 0m;
                _orderCount++;
                _grossTotal += total;
                if (NullIfBlank(order.CurrencyCode) is { } currency && !_currencies.Contains(currency))
                    _currencies.Add(currency);

                AddToGroup(_byStatus, order.Status.ToString(), total);
                AddToGroup(_byPackageStatus, order.OrderPackageStatus, total);
                AddToGroup(_byPaymentStatus, order.OrderPaymentStatus?.ToString(), total);
                AddToGroup(_bySalesChannel, order.SalesChannel?.Name, total);
                AddToGroup(_byShippingMethod, order.ShippingMethod?.ToString(), total);
                AddToGroup(_byStockLocation, order.StockLocation?.Name, total);
                if (NullIfBlank(order.CouponCode) is { } coupon)
                    AddToGroup(_byCoupon, coupon, total);
                foreach (var tagName in tags?.NamesOf(order.OrderTagIds) ?? [])
                    AddToGroup(_byTag, tagName, total);

                // Birden çok yöntemle ödenen sipariş (ör. hediye kartı + kredi kartı) her yöntemde bir kez sayılır.
                var paymentTypes = (order.PaymentMethods ?? []).Select(method => method.Type.ToString()).Distinct().ToList();
                if (paymentTypes.Count == 0)
                    AddToGroup(_byPaymentMethod, null, total);
                foreach (var paymentType in paymentTypes)
                    AddToGroup(_byPaymentMethod, paymentType, total);

                var isClosed = IkasOrderStates.IsClosed(order);
                AddInvoice(order, isClosed, total);

                if (isClosed)
                    continue;

                // Ödemesi gelmemiş (bekleyen, kısmen ödenmiş, durumu bilinmeyen) sipariş ciro sayılmaz; kapıda ödemeli siparişler
                // kaybolmasın diye ayrı toplanır.
                if (order.OrderPaymentStatus is not (OrderPaymentStatusEnum.PAID or OrderPaymentStatusEnum.OVER_PAID))
                {
                    _awaitingPaymentCount++;
                    _awaitingPaymentTotal += total;
                    continue;
                }

                _netOrderCount++;
                _netTotal += total;
                _netTotalAfterRefunds += order.NetTotalFinalPrice ?? total;
                _shippingFeeTotal += (order.ShippingLines ?? []).Sum(line => line.FinalPrice);
                _taxTotal += (order.TaxLines ?? []).Sum(line => line.Price);
                AddProducts(order);
            }
        }

        public IkasSalesSummary ToSummary(DateTime start, DateTime end) => new(
            start,
            end,
            _orderCount,
            _grossTotal,
            _netOrderCount,
            _netTotal,
            _netTotalAfterRefunds,
            _shippingFeeTotal,
            _taxTotal,
            _netOrderCount == 0 ? 0m : Math.Round(_netTotal / _netOrderCount, 2, MidpointRounding.AwayFromZero),
            _awaitingPaymentCount,
            _awaitingPaymentTotal,
            [.. _currencies],
            ToGroups(_byStatus),
            ToGroups(_byPackageStatus),
            ToGroups(_byPaymentStatus),
            ToGroups(_bySalesChannel),
            ToGroups(_byPaymentMethod),
            ToGroups(_byShippingMethod),
            ToGroups(_byStockLocation),
            [.. ToGroups(_byCoupon).Take(MaxCoupons)],
            [.. ToGroups(_byTag).Take(MaxTags)],
            ToGroups(_byInvoice),
            [.. _notInvoicedOrderNumbers],
            [.. _shippedNotInvoicedOrderNumbers],
            [.. _products.Values
                .OrderByDescending(product => product.Quantity)
                .Take(10)
                .Select(product => new IkasTopProduct(product.Name, product.Sku, product.Quantity, product.OrderCount))],
            "Tutarlar siparişin genel toplamıdır. Net ciro ödemesi alınmış siparişlerdir: taslak, iptal, tamamı iade edilmiş, ödemesi "
            + "başarısız ya da iade edilmiş siparişler sayılmaz; netTotal'dan kısmi iadeler düşülmemiştir, netTotalAfterRefunds aynı "
            + "siparişlerin kısmi iadeleri ve sonradan eklenen ürünleri yansıtılmış toplamıdır. shippingFeeTotal ve taxTotal aynı "
            + "siparişlerin kargo ücreti ve KDV toplamıdır. byPaymentMethod'da birden çok yöntemle ödenen sipariş her yöntemde sayılır; "
            + $"byCoupon en çok kullanılan {MaxCoupons} kupondur. byTag siparişlerin ikas etiketleridir (en çok {MaxTags}); birden çok "
            + "etiketli sipariş her etikette sayılır, etiketsiz sipariş yazılmaz. Etiketli siparişlerin listesi istenirse "
            + $"{IkasGetOrdersTool}'u tags ile çağır. Ödemesi bekleyen ya da kısmen ödenmiş "
            + "siparişler (kapıda ödeme dahil) ciroya girmez, awaitingPaymentCount / awaitingPaymentTotal'da ayrıca verilir; varsa "
            + "cevapta ayrıca söyle. En çok satanlar net siparişlerdendir. Birden çok para birimi varsa toplamlar karışıktır, bunu belirt. "
            + "Fatura durumu (byInvoice) siparişe ikas'ta eklenmiş faturaya göredir: faturayı kesen uygulama (e-fatura entegratörü) "
            + "faturayı siparişe ekler, çoğu mağazada sipariş kargoya verilince. \"Faturası kesilmemiş\" sorulunca 'Faturasız: kargoya "
            + "verilmemiş' ve 'Faturasız: kargoya verilmiş' gruplarının toplamını ver ve ayrımını söyle; dikkat edilmesi gereken kargoya "
            + "verildiği hâlde faturası kesilmemiş siparişlerdir. Taslak, iptal, iade ya da ödemesi başarısız faturasızlar ayrı gruptadır, "
            + $"varsa ayrıca söyle. notInvoicedOrderNumbers bu iki faturasız gruptan en çok {MaxNotInvoicedOrderNumbers}, "
            + "shippedNotInvoicedOrderNumbers kargoya verilmiş faturasızlardan en çok "
            + $"{MaxNotInvoicedOrderNumbers} siparişin numarasıdır; grup daha büyükse bunu belirt. Faturasız siparişlerin listesi "
            + $"(müşteri, tutar…) istenirse {IkasGetOrdersTool}'u invoiceStatus: notInvoiced ile çağır. Dönemde hiç faturalı sipariş yoksa "
            + "faturalar başka sistemde kesilip ikas'a yazılmıyor olabilir, bunu söyle.");

        private void AddInvoice(IkasOrder order, bool isClosed, decimal total)
        {
            if (IkasOrderStates.IsInvoiced(order))
            {
                AddToGroup(_byInvoice, Invoiced, total);
                return;
            }

            if (isClosed)
            {
                AddToGroup(_byInvoice, NotInvoicedClosed, total);
                return;
            }

            var isShipped = ShippedPackageStatuses.Contains(order.OrderPackageStatus?.Trim() ?? string.Empty);
            AddToGroup(_byInvoice, isShipped ? NotInvoicedShipped : NotInvoicedWaiting, total);

            if (NullIfBlank(order.OrderNumber) is not { } orderNumber)
                return;

            if (_notInvoicedOrderNumbers.Count < MaxNotInvoicedOrderNumbers)
                _notInvoicedOrderNumbers.Add(orderNumber);
            if (isShipped && _shippedNotInvoicedOrderNumbers.Count < MaxNotInvoicedOrderNumbers)
                _shippedNotInvoicedOrderNumbers.Add(orderNumber);
        }

        private void AddProducts(IkasOrder order)
        {
            var countedInOrder = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in order.OrderLineItems.Where(line => line.Status is not (OrderLineItemStatusEnum.CANCELLED or OrderLineItemStatusEnum.REFUNDED)))
            {
                var sku = NullIfBlank(line.Variant?.Sku);
                var key = sku ?? line.Variant?.Name ?? string.Empty;
                if (!_products.TryGetValue(key, out var product))
                    _products[key] = product = new IkasProductTotal(line.Variant?.Name, sku);

                product.Quantity += line.Quantity;
                if (countedInOrder.Add(key))
                    product.OrderCount++;
            }
        }

        private static void AddToGroup(Dictionary<string, IkasGroupTotal> groups, string? name, decimal total)
        {
            var key = NullIfBlank(name) ?? Unspecified;
            groups.TryGetValue(key, out var group);
            groups[key] = new IkasGroupTotal(group.Count + 1, group.Total + total);
        }

        private static List<IkasSummaryGroup> ToGroups(Dictionary<string, IkasGroupTotal> groups)
            => [.. groups.Select(group => new IkasSummaryGroup(group.Key, group.Value.Count, group.Value.Total)).OrderByDescending(group => group.Count)];
    }

    private readonly record struct IkasGroupTotal(int Count, decimal Total);

    private sealed class IkasProductTotal(string? name, string? sku)
    {
        public string? Name { get; } = name;
        public string? Sku { get; } = sku;
        public int Quantity { get; set; }
        public int OrderCount { get; set; }
    }

    private async Task<IkasCustomerListResult> GetIkasCustomerListAsync(Guid companyId, IkasCustomerQuery query, CancellationToken cancellationToken)
    {
        var page = await _ikasService.GetCustomersAsync(companyId, query, cancellationToken);

        return new IkasCustomerListResult(page.TotalCount, page.Page, page.HasNext, page.Customers.Select(customer => new IkasCustomerListItem(
            customer.Id,
            NullIfBlank($"{customer.FirstName} {customer.LastName}"),
            NullIfBlank(customer.Email),
            NullIfBlank(customer.Phone),
            customer.OrderCount,
            customer.TotalOrderPrice,
            FromIkasTime(customer.FirstOrderDate),
            FromIkasTime(customer.LastOrderDate),
            FromIkasTime(customer.CreatedAt),
            NullIfBlank(customer.SubscriptionStatus),
            NullIfBlank(customer.Note))).ToList());
    }

    private async Task<IkasProductListResult> GetIkasProductListAsync(Guid companyId, IkasProductsByDateQuery query, CancellationToken cancellationToken)
    {
        var page = await _ikasService.GetProductsByDateRangeAsync(companyId, query, cancellationToken);

        return new IkasProductListResult(page.Page, page.HasNext, page.Products.Select(product =>
        {
            var prices = product.Variants
                .Select(variant => variant.DiscountPrice is > 0 ? variant.DiscountPrice : variant.SellPrice)
                .Where(price => price is > 0)
                .ToList();

            return new IkasProductListItem(
                product.Id,
                product.Name,
                NullIfBlank(product.Brand),
                product.TotalStock,
                product.Variants.Count,
                prices.Min(),
                prices.Max(),
                product.Variants.Select(variant => variant.Currency).FirstOrDefault(currency => !string.IsNullOrWhiteSpace(currency)),
                product.UpdatedAt?.ToLocalTime());
        }).ToList());
    }

    private static DateTime? FromIkasTime(long? milliseconds) =>
        milliseconds is > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds.Value).LocalDateTime : null;

    private sealed record IkasSalesSummary(
        DateTime StartDate,
        DateTime EndDate,
        int OrderCount,
        decimal GrossTotal,
        int NetOrderCount,
        decimal NetTotal,
        decimal NetTotalAfterRefunds,
        decimal ShippingFeeTotal,
        decimal TaxTotal,
        decimal AverageBasket,
        int AwaitingPaymentCount,
        decimal AwaitingPaymentTotal,
        List<string> Currencies,
        List<IkasSummaryGroup> ByStatus,
        List<IkasSummaryGroup> ByPackageStatus,
        List<IkasSummaryGroup> ByPaymentStatus,
        List<IkasSummaryGroup> BySalesChannel,
        List<IkasSummaryGroup> ByPaymentMethod,
        List<IkasSummaryGroup> ByShippingMethod,
        List<IkasSummaryGroup> ByStockLocation,
        List<IkasSummaryGroup> ByCoupon,
        List<IkasSummaryGroup> ByTag,
        List<IkasSummaryGroup> ByInvoice,
        List<string> NotInvoicedOrderNumbers,
        List<string> ShippedNotInvoicedOrderNumbers,
        List<IkasTopProduct> TopProducts,
        string Note);

    private sealed record IkasSummaryGroup(string Name, int Count, decimal Total);

    private sealed record IkasTopProduct(string? Name, string? Sku, int Quantity, int OrderCount);

    private sealed record IkasCustomerListResult(int TotalCount, int Page, bool HasNext, List<IkasCustomerListItem> Customers);

    private sealed record IkasCustomerListItem(
        string CustomerId,
        string? FullName,
        string? Email,
        string? Phone,
        double? OrderCount,
        double? TotalOrderPrice,
        DateTime? FirstOrderDate,
        DateTime? LastOrderDate,
        DateTime? CreatedDate,
        string? SubscriptionStatus,
        string? Note);

    private sealed record IkasProductListResult(int Page, bool HasNext, List<IkasProductListItem> Products);

    private sealed record IkasProductListItem(
        string ProductId,
        string Name,
        string? Brand,
        decimal TotalStock,
        int VariantCount,
        decimal? MinPrice,
        decimal? MaxPrice,
        string? Currency,
        DateTime? UpdatedDate);
}
