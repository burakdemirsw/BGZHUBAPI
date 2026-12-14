using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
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
    private const int IkasSummaryMaxPages = 10;
    private const int IkasSummaryMaxOrders = IkasSummaryPageSize * IkasSummaryMaxPages;

    /// <summary>Sipariş okuyan araçların ortak kuralı: uzun dönem istek sınırını tüketir (<see cref="IkasOrderRange"/>).</summary>
    private const string IkasLongPeriodRule =
        "Daha uzun dönem istenirse onu parçalara bölüp art arda çağırma: İkas'ın istek sınırı olduğunu, dönemi kısaltabileceğini ya da ERP'si "
        + "bağlıysa aynı soruyu ona (ör. @nebim) sorabileceğini söyle; istersen son günlerin sonucunu ver ve hangi günler olduğunu yaz.";

    /// <summary>
    /// listOrder'ın orderPackageStatus filtresinde kullanılabilen kodlar (ikas Admin API).
    /// </summary>
    private static readonly List<string> IkasOrderPackageStatusCodes =
    [
        "UNFULFILLED", "PARTIALLY_FULFILLED", "READY_FOR_SHIPMENT", "PARTIALLY_READY_FOR_SHIPMENT", "READY_FOR_PICK_UP",
        "FULFILLED", "DELIVERED", "PARTIALLY_DELIVERED", "UNABLE_TO_DELIVER", "CANCEL_REQUESTED", "CANCEL_REJECTED",
        "CANCELLED", "PARTIALLY_CANCELLED", "REFUND_REQUESTED", "REFUND_REQUEST_ACCEPTED", "REFUND_REJECTED", "REFUNDED",
        "PARTIALLY_REFUNDED", "RETURN_PARCEL_WAITING", "RETURN_IN_TRANSIT", "RETURN_DELIVERED", "RETURN_REJECTED"
    ];

    /// <summary>
    /// Satış özetinde ciroya sayılmayan sipariş durumları.
    /// </summary>
    private static readonly HashSet<OrderStatusEnum> IkasNonRevenueStatuses =
    [
        OrderStatusEnum.DRAFT,
        OrderStatusEnum.CANCELLED,
        OrderStatusEnum.REFUNDED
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
                "İkas'ta verilen tarih aralığının satış özeti: sipariş adedi, brüt ciro, iptal / iade hariç net ciro, ortalama sepet; sipariş, "
                + "gönderim ve ödeme durumuna, satış kanalına göre dağılım; en çok satan 10 ürün (adet). \"Bu ay ne kadar sattık\", "
                + $"\"en çok satan ürünler\" gibi sorularda kullan. Tarih aralığı en fazla {IkasOrderRange.MaxDays} gün olabilir. Aralıkta {IkasSummaryMaxOrders} "
                + "siparişten çok varsa özet çıkmaz, sipariş sayısı ve uygun parça uzunluğu döner; yalnız bu durumda o uzunlukta parçalarla yeniden çağır. isTruncated=true "
                + $"ise sonuç eksiktir, bunu söyle. {IkasLongPeriodRule}",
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
                + "göster, yalnızca kullanıcı ürünleri ve yeni adetleri açıkça onayladıktan sonra çağır. Birden çok depo varsa hangisi "
                + "olduğunu kullanıcıya sor. isAccepted=false ise değişikliğin yazılmadığını söyle.",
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
                    }
                },
                ["items"]),
            BuildTool(IkasUpdatePricesTool,
                "İkas'ta varyantların satış ve / veya indirimli fiyatını değiştirir (tek seferde en fazla 20 varyant, varsayılan fiyat listesi). "
                + "Verilmeyen fiyat mevcut değerinde kalır; indirimi kaldırmak için removeDiscount=true ver. Bu bir yazma işlemidir ve sitedeki "
                + "satış fiyatını değiştirir: önce ikas_get_products ile mevcut fiyatı göster, yalnızca kullanıcı ürünleri ve yeni fiyatları "
                + "açıkça onayladıktan sonra çağır. Ürünün bütün bedenleri / renkleri değişecekse her varyantı ayrı satır olarak gönder.",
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
                    }
                },
                ["items"]),
            BuildTool(IkasFulfillOrderTool,
                "İkas siparişinin gönderilmeyi bekleyen bütün ürünlerini kargoya verildi yapar; istenirse kargo firması ve takip bilgisini yazar, "
                + "müşteriye bildirim gönderir. Bu bir yazma işlemidir ve müşterinin gördüğü sipariş durumunu değiştirir: önce siparişi göster "
                + "(ödemesi PAID değilse kullanıcıyı uyar), yalnızca kullanıcı siparişi, takip bilgisini ve bildirim gidip gitmeyeceğini açıkça "
                + "onayladıktan sonra çağır. Paketi zaten oluşturulmuş siparişte ikas_update_package_status kullan.",
                IkasCredentialHint,
                new()
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." },
                    ["cargoCompany"] = new() { Type = "string", Description = "Kargo firması (opsiyonel)." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel)." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel)." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise müşteriye bildirim gider. Varsayılan false." }
                },
                ["orderNumber"]),
            BuildTool(IkasUpdatePackageStatusTool,
                "İkas siparişinin var olan paketinin durumunu (kargoya hazır, kargoya verildi, teslim edildi, teslim edilemedi) ve kargo takip "
                + "bilgisini değiştirir. Bu bir yazma işlemidir ve müşterinin gördüğü durumu değiştirir: önce siparişi göster, yalnızca kullanıcı "
                + "siparişi ve yeni durumu açıkça onayladıktan sonra çağır. İptal ve iade bu araçla yapılamaz.",
                IkasCredentialHint,
                new()
                {
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (zorunlu)." },
                    ["status"] = new() { Type = "string", Enum = ["READY_FOR_SHIPMENT", "FULFILLED", "DELIVERED", "UNABLE_TO_DELIVER"], Description = "Yeni paket durumu (zorunlu)." },
                    ["packageNumber"] = new() { Type = "string", Description = "Paket numarası; siparişte birden çok paket varsa zorunlu." },
                    ["cargoCompany"] = new() { Type = "string", Description = "Kargo firması (opsiyonel)." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel)." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel)." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise takip bilgisiyle birlikte müşteriye bildirim gider. Varsayılan false." }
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
                () => GetIkasSalesSummaryAsync(companyId, args, cancellationToken), r => r.OrderCount);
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
        var query = IkasOrderRange.Apply(new IkasOrderQuery(StartDate: start, EndDate: end, Limit: IkasSummaryPageSize), DateTime.Now);
        var orders = new List<IkasOrder>();
        var isTruncated = false;

        for (var page = 1; ; page++)
        {
            var batch = await _ikasService.GetOrdersAsync(companyId, query with { Page = page }, cancellationToken);

            // Sığmayacağı ilk sayfadan bellidir: kalan sayfalar eksik bir özet için okunmaz.
            if (page == 1 && FindIkasSummaryDays(end - start, batch.TotalCount) is { } days)
                throw AppErrors.IkasSummaryTooManyOrders(batch.TotalCount, IkasSummaryMaxOrders, days);

            orders.AddRange(batch.Orders);

            if (!batch.HasNext)
                break;
            if (page == IkasSummaryMaxPages)
            {
                isTruncated = true;
                break;
            }
        }

        static decimal Total(IkasOrder order) => order.TotalFinalPrice ?? order.TotalPrice ?? 0m;
        static bool IsRevenue(IkasOrder order) =>
            !IkasNonRevenueStatuses.Contains(order.Status) && order.OrderPaymentStatus != OrderPaymentStatusEnum.FAILED;
        static List<IkasSummaryGroup> GroupBy(IEnumerable<IkasOrder> source, Func<IkasOrder, string?> key) => source
            .GroupBy(order => NullIfBlank(key(order)) ?? "Belirtilmemiş")
            .Select(group => new IkasSummaryGroup(group.Key, group.Count(), group.Sum(Total)))
            .OrderByDescending(group => group.Count)
            .ToList();

        var revenueOrders = orders.Where(IsRevenue).ToList();
        var netTotal = revenueOrders.Sum(Total);

        var topProducts = revenueOrders
            .SelectMany(order => order.OrderLineItems
                .Where(line => line.Status is not (OrderLineItemStatusEnum.CANCELLED or OrderLineItemStatusEnum.REFUNDED))
                .Select(line => (OrderId: order.Id, Line: line)))
            .GroupBy(x => NullIfBlank(x.Line.Variant?.Sku) ?? x.Line.Variant?.Name ?? string.Empty)
            .Select(group => new IkasTopProduct(
                group.First().Line.Variant?.Name,
                NullIfBlank(group.First().Line.Variant?.Sku),
                group.Sum(x => x.Line.Quantity),
                group.Select(x => x.OrderId).Distinct().Count()))
            .OrderByDescending(product => product.Quantity)
            .Take(10)
            .ToList();

        return new IkasSalesSummary(
            start,
            end,
            orders.Count,
            isTruncated,
            orders.Sum(Total),
            revenueOrders.Count,
            netTotal,
            revenueOrders.Count == 0 ? 0m : Math.Round(netTotal / revenueOrders.Count, 2, MidpointRounding.AwayFromZero),
            orders.Select(order => order.CurrencyCode).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct().ToList(),
            GroupBy(orders, order => order.Status.ToString()),
            GroupBy(orders, order => order.OrderPackageStatus),
            GroupBy(orders, order => order.OrderPaymentStatus?.ToString()),
            GroupBy(orders, order => order.SalesChannel?.Name),
            topProducts,
            "Tutarlar siparişin genel toplamıdır. Net ciroya taslak, iptal ve tamamı iade edilmiş siparişler ile ödemesi başarısız "
            + "olanlar sayılmaz; kısmi iadeler düşülmemiştir. Birden çok para birimi varsa toplamlar karışıktır, bunu belirt.");
    }

    /// <summary>Siparişler tek özete sığmıyorsa sığacağı gün sayısı; sığıyorsa ya da aralık zaten bir günse null.</summary>
    private static int? FindIkasSummaryDays(TimeSpan range, int orderCount)
        => orderCount > IkasSummaryMaxOrders && range > TimeSpan.FromDays(1)
            ? Math.Max(1, (int)(range.TotalDays * IkasSummaryMaxOrders / orderCount))
            : null;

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
        bool IsTruncated,
        decimal GrossTotal,
        int NetOrderCount,
        decimal NetTotal,
        decimal AverageBasket,
        List<string> Currencies,
        List<IkasSummaryGroup> ByStatus,
        List<IkasSummaryGroup> ByPackageStatus,
        List<IkasSummaryGroup> ByPaymentStatus,
        List<IkasSummaryGroup> BySalesChannel,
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
