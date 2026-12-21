using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed partial class ShopifyChatService(IShopifyService shopifyService) : IShopifyChatService
{
    /// <summary>Stok / fiyat değişikliğinde tek seferde en çok varyant.</summary>
    public const int MaxChangeItems = 20;

    // 250 sayfa × 40 sipariş: özet en çok 10.000 sipariş okur.
    private const int MaxSalesPages = 250;
    private const int MaxStockQuantity = 1_000_000;
    private const string OrderGidPrefix = "gid://shopify/Order/";
    private const string CreateFulfillmentAction = "CREATE_FULFILLMENT";

    /// <summary>Gönderinin kargodaki durumu olarak yazılabilenler (Shopify FulfillmentEventStatus).</summary>
    public static readonly IReadOnlyList<string> FulfillmentEventStatuses =
        ["CARRIER_PICKED_UP", "IN_TRANSIT", "OUT_FOR_DELIVERY", "ATTEMPTED_DELIVERY", "DELAYED", "READY_FOR_PICKUP", "DELIVERED", "FAILURE"];

    private static readonly HashSet<string> OpenFulfillmentOrderStatuses = new(StringComparer.OrdinalIgnoreCase) { "OPEN", "IN_PROGRESS" };
    private static readonly HashSet<string> ClosedFulfillmentStatuses = new(StringComparer.OrdinalIgnoreCase) { "CANCELLED", "ERROR", "FAILURE" };

    // ══════════════════════════════════════════════════════════════
    // Okuma
    // ══════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<ShopifyChatOrder?> FindOrderAsync(Guid companyId, string orderReference, CancellationToken cancellationToken = default)
    {
        var reference = orderReference?.Trim() ?? string.Empty;
        if (reference.Length == 0)
            return null;

        // Sipariş numaraları küçüktür; 8 haneyi aşan sayı Shopify kimliğidir (ShopifyGraphQlQueries.BuildOrderByIdQuery ile aynı kural).
        if (reference.StartsWith("gid://", StringComparison.OrdinalIgnoreCase)
            || (long.TryParse(reference, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 99_999_999))
        {
            var gid = reference.StartsWith("gid://", StringComparison.OrdinalIgnoreCase) ? reference : OrderGidPrefix + reference;
            var single = await shopifyService.RunAsync<OrderData>(companyId, ShopifyChatQueries.OrderById, new { id = gid }, false, cancellationToken);
            return single.Order is null ? null : ToChatOrder(single.Order);
        }

        var number = CleanOrderNumber(reference);
        if (number.Length == 0)
            return null;

        var search = $"name:{Quote("#" + number)} OR name:{Quote(number)}";
        var data = await shopifyService.RunAsync<OrdersData>(companyId, ShopifyChatQueries.OrdersBySearch, new { query = search }, false, cancellationToken);

        // Arama numaranın bir parçasıyla da eşleşebilir; yalnız aynı numaralı sipariş alınır.
        return (data.Orders?.Nodes ?? [])
            .FirstOrDefault(order => string.Equals(CleanOrderNumber(order.Name), number, StringComparison.OrdinalIgnoreCase)) is { } match
                ? ToChatOrder(match)
                : null;
    }

    /// <summary>Liste sayfası en çok bu kadar sipariştir (sorgu maliyeti).</summary>
    public const int MaxOrderListPageSize = 10;

    /// <inheritdoc />
    public async Task<ShopifyChatOrderPage> ListOrdersAsync(Guid companyId, ShopifyOrderListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.StartDate is { } start && query.EndDate is { } end && start > end)
            throw AppErrors.ShopifyInvalidRequest("startDate, endDate değerinden büyük olamaz.");

        var search = ShopifyGraphQlQueries.BuildOrderListSearchQuery(query);
        var data = await shopifyService.RunAsync<OrdersData>(companyId, ShopifyChatQueries.OrderList, new
        {
            first = Math.Clamp(query.Limit, 1, MaxOrderListPageSize),
            after = Blank(query.After),
            query = search
        }, false, cancellationToken);

        var orders = (data.Orders?.Nodes ?? []).Select(ToChatOrder).ToList();
        var hasNextPage = data.Orders?.PageInfo?.HasNextPage ?? false;

        // Tek sayfaya sığan listede sayı zaten bellidir; Shopify'a ayrıca sorulmaz.
        var count = !hasNextPage && string.IsNullOrWhiteSpace(query.After)
            ? ((int Count, bool IsAtLeast)?)(orders.Count, false)
            : await CountOrdersAsync(companyId, search, cancellationToken);

        return new ShopifyChatOrderPage(hasNextPage, Blank(data.Orders?.PageInfo?.EndCursor), count?.Count, count?.IsAtLeast ?? false, orders);
    }

    /// <inheritdoc />
    public async Task<(int Count, bool IsAtLeast)?> CountOrdersAsync(Guid companyId, string? searchQuery, CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await shopifyService.RunAsync<CountData>(
                companyId, ShopifyChatQueries.OrdersCount, new { query = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery }, false, cancellationToken);
            return data.OrdersCount is { } count
                ? (count.Count, !string.Equals(count.Precision, "EXACT", StringComparison.OrdinalIgnoreCase))
                : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sayı yalnız ek bilgidir; okunamazsa liste yine döner.
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ShopifyLocationResponse>> GetLocationsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var data = await shopifyService.RunAsync<LocationsData>(companyId, ShopifyChatQueries.Locations, null, false, cancellationToken);
        return (data.Locations?.Nodes ?? [])
            .Select(location => new ShopifyLocationResponse(location.Id, location.Name ?? location.Id, Blank(location.Address?.City), location.IsActive, location.FulfillsOnlineOrders))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<ShopifySalesScanResult> ScanSalesOrdersAsync(
        Guid companyId, DateTime startDate, DateTime endDate, Action<IReadOnlyList<ShopifySalesOrder>> onPage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(onPage);

        var search = $"created_at:>='{FormatSearchDate(startDate)}' AND created_at:<='{FormatSearchDate(endDate)}'";
        var orderCount = 0;
        string? after = null;

        for (var page = 0; page < MaxSalesPages; page++)
        {
            SalesData data;
            try
            {
                data = await shopifyService.RunAsync<SalesData>(
                    companyId, ShopifyChatQueries.SalesOrders,
                    new { first = ShopifyChatQueries.SalesPageSize, after, query = search }, false, cancellationToken);
            }
            catch (Exception ex) when (page > 0 && ex is not OperationCanceledException)
            {
                return new ShopifySalesScanResult(orderCount, $"{orderCount} sipariş okunduktan sonra Shopify'dan cevap alınamadı: {ex.Message}");
            }

            var orders = (data.Orders?.Nodes ?? []).Select(ToSalesOrder).ToList();
            orderCount += orders.Count;
            onPage(orders);

            if (data.Orders?.PageInfo is not { HasNextPage: true, EndCursor: { Length: > 0 } cursor })
                return new ShopifySalesScanResult(orderCount, null);

            after = cursor;
        }

        return new ShopifySalesScanResult(orderCount,
            $"Tek seferde en çok {MaxSalesPages * ShopifyChatQueries.SalesPageSize:N0} sipariş okunur; dönemin kalan siparişleri sayılmadı, dönemi bölün.");
    }

    // ══════════════════════════════════════════════════════════════
    // Stok
    // ══════════════════════════════════════════════════════════════

    /// <summary>Shopify'a sormadan yapılan denetim; onay özeti gösterilmeden önce de çalışır.</summary>
    public static void ValidateStockChange(ShopifyStockChangeRequest request)
    {
        var items = RequireItems(request?.Items);
        foreach (var item in items)
        {
            var code = RequireCode(item.Code);
            if (item.Quantity is not { } quantity)
                throw AppErrors.ShopifyInvalidRequest($"{code}: yeni stok (quantity) zorunludur.");
            if (quantity < 0 || quantity > MaxStockQuantity || quantity != decimal.Truncate(quantity))
                throw AppErrors.ShopifyInvalidRequest($"{code}: stok 0 ile {MaxStockQuantity:N0} arasında tam sayı olmalıdır.");
        }

        RequireDistinctCodes(items.Select(item => (item.Code!, item.LocationId)));
    }

    /// <inheritdoc />
    public async Task<List<ShopifyStockChangeResult>> ChangeVariantStocksAsync(
        Guid companyId, ShopifyStockChangeRequest request, CancellationToken cancellationToken = default)
    {
        ValidateStockChange(request);

        // Bütün satırlar önce çözülür: biri bulunamazsa hiçbiri yazılmaz.
        var changes = new List<(ShopifyStockChangeItem Item, VariantNode Variant, InventoryLevelNode Level)>();
        foreach (var item in request.Items!)
        {
            var (variant, _) = await FindVariantAsync(companyId, item.Code!, cancellationToken);
            if (variant.InventoryItem is not { } inventory)
                throw AppErrors.ShopifyInvalidRequest($"{item.Code}: varyantın stok kaydı okunamadı.");
            if (!inventory.Tracked)
                throw AppErrors.ShopifyInvalidRequest($"{item.Code}: Shopify'da bu varyantın stok takibi kapalı; önce Shopify'da \"Stoğu takip et\" açılmalı.");

            changes.Add((item, variant, ResolveLevel(item, inventory)));
        }

        await SetStocksAsync(companyId, changes.Select(change => new StockQuantity(
            change.Variant.InventoryItem!.Id, change.Level.Location!.Id, (int)change.Item.Quantity!.Value, AvailableOf(change.Level))).ToList(), cancellationToken);

        return changes.Select(change => new ShopifyStockChangeResult(
            change.Variant.Product?.Title ?? change.Item.Code!,
            DefaultTitle(change.Variant.Title),
            Blank(change.Variant.Sku),
            change.Item.Code!.Trim(),
            change.Level.Location!.Name,
            AvailableOf(change.Level),
            (int)change.Item.Quantity!.Value)).ToList();
    }

    private static InventoryLevelNode ResolveLevel(ShopifyStockChangeItem item, InventoryItemNode inventory)
    {
        var levels = (inventory.InventoryLevels?.Nodes ?? []).Where(level => level.Location is not null).ToList();
        if (!string.IsNullOrWhiteSpace(item.LocationId))
        {
            return levels.FirstOrDefault(level => string.Equals(level.Location!.Id, item.LocationId.Trim(), StringComparison.Ordinal))
                ?? throw AppErrors.ShopifyInvalidRequest(
                    $"{item.Code}: varyant bu depoda tutulmuyor. Tutulduğu depolar: {DescribeLevels(levels)}.");
        }

        return levels.Count switch
        {
            1 => levels[0],
            0 => throw AppErrors.ShopifyInvalidRequest($"{item.Code}: varyant hiçbir depoda tutulmuyor; Shopify'da önce bir depoya eklenmeli."),
            _ => throw AppErrors.ShopifyInvalidRequest(
                $"{item.Code}: varyant birden çok depoda tutuluyor ({DescribeLevels(levels)}); hangi depo olduğunu kullanıcıya sorup locationId ver.")
        };
    }

    private sealed record StockQuantity(string InventoryItemId, string LocationId, int Quantity, int PreviousQuantity);

    /// <summary>
    /// 2026-04'ten itibaren her satır <c>changeFromQuantity</c> (okunan stok; arada değiştiyse Shopify reddeder) ister, eski
    /// sürümler <c>ignoreCompareQuantity</c> ister. Mağazanın sürümü önce yeni biçimle denenir; Shopify alanı tanımazsa istek
    /// çalışmadan reddedilir ve eski biçimle gönderilir.
    /// </summary>
    private async Task SetStocksAsync(Guid companyId, List<StockQuantity> quantities, CancellationToken cancellationToken)
    {
        StockData data;
        try
        {
            data = await shopifyService.RunAsync<StockData>(companyId, ShopifyChatQueries.SetStocks, new
            {
                input = new
                {
                    name = "available",
                    reason = "correction",
                    quantities = quantities.Select(quantity => new
                    {
                        inventoryItemId = quantity.InventoryItemId,
                        locationId = quantity.LocationId,
                        quantity = quantity.Quantity,
                        changeFromQuantity = quantity.PreviousQuantity
                    })
                },
                key = Guid.NewGuid().ToString()
            }, true, cancellationToken);
        }
        catch (AppException ex) when (ex.Message.Contains("changeFromQuantity", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("idempotent", StringComparison.OrdinalIgnoreCase))
        {
            data = await shopifyService.RunAsync<StockData>(companyId, ShopifyChatQueries.SetStocksLegacy, new
            {
                input = new
                {
                    name = "available",
                    reason = "correction",
                    ignoreCompareQuantity = true,
                    quantities = quantities.Select(quantity => new
                    {
                        inventoryItemId = quantity.InventoryItemId,
                        locationId = quantity.LocationId,
                        quantity = quantity.Quantity
                    })
                }
            }, true, cancellationToken);
        }

        ThrowIfUserErrors(data.InventorySetQuantities?.UserErrors, "Stok değişmedi");
        if (data.InventorySetQuantities?.InventoryAdjustmentGroup is null && quantities.Any(quantity => quantity.Quantity != quantity.PreviousQuantity))
            throw new InvalidOperationException("Shopify stok değişikliğinin sonucunu döndürmedi; stoğu yeniden okuyup kontrol edin.");
    }

    // ══════════════════════════════════════════════════════════════
    // Fiyat
    // ══════════════════════════════════════════════════════════════

    /// <summary>Shopify'a sormadan yapılan denetim; onay özeti gösterilmeden önce de çalışır.</summary>
    public static void ValidatePriceChange(ShopifyPriceChangeRequest request)
    {
        var items = RequireItems(request?.Items);
        foreach (var item in items)
        {
            var code = RequireCode(item.Code);
            if (item.Price is null && item.CompareAtPrice is null && !item.RemoveCompareAtPrice)
                throw AppErrors.ShopifyInvalidRequest($"{code}: değişecek fiyat yok; price, compareAtPrice ya da removeCompareAtPrice ver.");
            if (item.Price is <= 0)
                throw AppErrors.ShopifyInvalidRequest($"{code}: satış fiyatı (price) sıfırdan büyük olmalıdır.");
            if (item.CompareAtPrice is <= 0)
                throw AppErrors.ShopifyInvalidRequest($"{code}: üstü çizili fiyat (compareAtPrice) sıfırdan büyük olmalıdır.");
            if (item.RemoveCompareAtPrice && item.CompareAtPrice is not null)
                throw AppErrors.ShopifyInvalidRequest($"{code}: compareAtPrice ile removeCompareAtPrice birlikte verilemez.");
            if (item.Price is { } price && item.CompareAtPrice is { } compareAt && compareAt <= price)
                throw AppErrors.ShopifyInvalidRequest($"{code}: üstü çizili fiyat (compareAtPrice) satış fiyatından (price) büyük olmalıdır.");
        }

        RequireDistinctCodes(items.Select(item => (item.Code!, (string?)null)));
    }

    /// <inheritdoc />
    public async Task<List<ShopifyPriceChangeResult>> ChangeVariantPricesAsync(
        Guid companyId, ShopifyPriceChangeRequest request, CancellationToken cancellationToken = default)
    {
        ValidatePriceChange(request);

        var changes = new List<(ShopifyPriceChangeItem Item, VariantNode Variant, string? Currency, decimal? NewPrice, decimal? NewCompareAt)>();
        foreach (var item in request.Items!)
        {
            var (variant, currency) = await FindVariantAsync(companyId, item.Code!, cancellationToken);
            var newPrice = item.Price ?? ParseMoney(variant.Price);
            var newCompareAt = item.RemoveCompareAtPrice ? null : item.CompareAtPrice ?? ParseMoney(variant.CompareAtPrice);
            if (newPrice is { } price && newCompareAt is { } compareAt && compareAt <= price)
                throw AppErrors.ShopifyInvalidRequest(
                    $"{item.Code}: üstü çizili fiyat ({FormatMoney(compareAt)}) satış fiyatından ({FormatMoney(price)}) büyük olmalıdır; kaldırmak için removeCompareAtPrice ver.");

            changes.Add((item, variant, currency, newPrice, newCompareAt));
        }

        var results = new List<ShopifyPriceChangeResult>();
        foreach (var product in changes.GroupBy(change => change.Variant.Product?.Id ?? string.Empty))
        {
            var variants = new JsonArray();
            foreach (var change in product)
            {
                var input = new JsonObject { ["id"] = change.Variant.Id };
                if (change.Item.Price is { } price)
                    input["price"] = FormatMoney(price);
                if (change.Item.CompareAtPrice is { } compareAt)
                    input["compareAtPrice"] = FormatMoney(compareAt);
                else if (change.Item.RemoveCompareAtPrice)
                    input["compareAtPrice"] = null;
                variants.Add(input);
            }

            var data = await shopifyService.RunAsync<PriceData>(
                companyId, ShopifyChatQueries.UpdateVariantPrices, new JsonObject { ["productId"] = product.Key, ["variants"] = variants }, true, cancellationToken);

            var done = results.Count == 0 ? string.Empty : $"{results.Count} varyantın fiyatı değişti; ";
            ThrowIfUserErrors(data.ProductVariantsBulkUpdate?.UserErrors, $"{done}{product.First().Variant.Product?.Title} ürününün fiyatı değişmedi");

            results.AddRange(product.Select(change => new ShopifyPriceChangeResult(
                change.Variant.Product?.Title ?? change.Item.Code!,
                DefaultTitle(change.Variant.Title),
                Blank(change.Variant.Sku),
                change.Item.Code!.Trim(),
                change.Currency,
                ParseMoney(change.Variant.Price),
                ParseMoney(change.Variant.CompareAtPrice),
                change.NewPrice,
                change.NewCompareAt)));
        }

        return results;
    }

    // ══════════════════════════════════════════════════════════════
    // Gönderi
    // ══════════════════════════════════════════════════════════════

    /// <summary>Shopify'a sormadan yapılan denetim; onay özeti gösterilmeden önce de çalışır.</summary>
    public static void ValidateFulfillRequest(ShopifyFulfillOrderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.OrderNumber))
            throw AppErrors.ShopifyInvalidRequest("Sipariş numarası (orderNumber) zorunludur.");

        ValidateTracking(request.TrackingNumber, request.TrackingLink);
    }

    /// <summary>Shopify'a sormadan yapılan denetim; onay özeti gösterilmeden önce de çalışır.</summary>
    public static void ValidateFulfillmentUpdate(ShopifyUpdateFulfillmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.OrderNumber))
            throw AppErrors.ShopifyInvalidRequest("Sipariş numarası (orderNumber) zorunludur.");
        if (request.FulfillmentNumber is < 1)
            throw AppErrors.ShopifyInvalidRequest("fulfillmentNumber 1 ya da daha büyük olmalıdır.");

        var hasTracking = !string.IsNullOrWhiteSpace(request.CargoCompany) || !string.IsNullOrWhiteSpace(request.TrackingNumber)
            || !string.IsNullOrWhiteSpace(request.TrackingLink);
        if (string.IsNullOrWhiteSpace(request.Status) && !hasTracking)
            throw AppErrors.ShopifyInvalidRequest("Değişecek bilgi yok: kargodaki durum (status) ya da takip bilgisi ver.");
        if (!string.IsNullOrWhiteSpace(request.Status) && !FulfillmentEventStatuses.Contains(request.Status.Trim().ToUpperInvariant()))
            throw AppErrors.ShopifyInvalidRequest($"Durum tanınmadı: {request.Status}. Kullanılabilenler: {string.Join(", ", FulfillmentEventStatuses)}.");

        ValidateTracking(request.TrackingNumber, request.TrackingLink);
    }

    /// <inheritdoc />
    public async Task<ShopifyFulfillmentResult> FulfillOrderAsync(Guid companyId, ShopifyFulfillOrderRequest request, CancellationToken cancellationToken = default)
    {
        ValidateFulfillRequest(request);

        var order = await RequireOrderAsync(companyId, request.OrderNumber!, cancellationToken);
        if (order.CancelledAt is not null)
            throw AppErrors.ShopifyInvalidRequest($"{order.Name} iptal edilmiş; kargoya verilemez.");

        var data = await shopifyService.RunAsync<FulfillmentOrdersData>(
            companyId, ShopifyChatQueries.FulfillmentOrders, new { id = order.Id }, false, cancellationToken);
        var openOrders = (data.Order?.FulfillmentOrders?.Nodes ?? [])
            .Where(item => OpenFulfillmentOrderStatuses.Contains(item.Status ?? string.Empty)
                && (item.SupportedActions ?? []).Any(action => string.Equals(action.Action, CreateFulfillmentAction, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (openOrders.Count == 0)
            throw AppErrors.ShopifyInvalidRequest(
                $"{order.Name} siparişinde kargoya verilecek ürün yok: ürünlerin hepsi gönderilmiş, beklemeye alınmış ya da başka bir uygulama tarafından gönderiliyor.");

        var fulfillment = new JsonObject
        {
            ["lineItemsByFulfillmentOrder"] = new JsonArray([.. openOrders.Select(item => (JsonNode)new JsonObject { ["fulfillmentOrderId"] = item.Id })]),
            ["notifyCustomer"] = request.NotifyCustomer
        };
        if (BuildTracking(request.CargoCompany, request.TrackingNumber, request.TrackingLink) is { } tracking)
            fulfillment["trackingInfo"] = tracking;

        var result = await RunWithLegacyNameAsync<CreateFulfillmentData>(
            companyId, ShopifyChatQueries.CreateFulfillment, () => new JsonObject { ["fulfillment"] = fulfillment.DeepClone() }, cancellationToken);
        ThrowIfUserErrors((result.FulfillmentCreate ?? result.FulfillmentCreateV2)?.UserErrors, $"{order.Name} kargoya verilmedi");

        return await ReadFulfillmentResultAsync(companyId, order, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ShopifyFulfillmentResult> UpdateFulfillmentAsync(
        Guid companyId, ShopifyUpdateFulfillmentRequest request, CancellationToken cancellationToken = default)
    {
        ValidateFulfillmentUpdate(request);

        var order = await RequireOrderAsync(companyId, request.OrderNumber!, cancellationToken);
        var fulfillment = SelectFulfillment(order, request.FulfillmentNumber);

        var hasTracking = !string.IsNullOrWhiteSpace(request.CargoCompany) || !string.IsNullOrWhiteSpace(request.TrackingNumber)
            || !string.IsNullOrWhiteSpace(request.TrackingLink);
        if (hasTracking)
        {
            // Shopify takip bilgisini bütünüyle değiştirir: verilmeyen alan bugünkü değerinde kalsın. Numara değiştiyse eski bağlantı
            // yeni numaraya ait olmadığından taşınmaz.
            var number = Blank(request.TrackingNumber) ?? fulfillment.TrackingNumber;
            var isNewNumber = Blank(request.TrackingNumber) is { } given && !string.Equals(given, fulfillment.TrackingNumber, StringComparison.Ordinal);
            var link = Blank(request.TrackingLink) ?? (isNewNumber ? null : fulfillment.TrackingUrl);
            var tracking = BuildTracking(Blank(request.CargoCompany) ?? fulfillment.CargoCompany, number, link) ?? new JsonObject();

            var result = await RunWithLegacyNameAsync<UpdateTrackingData>(companyId, ShopifyChatQueries.UpdateTracking, () => new JsonObject
            {
                ["fulfillmentId"] = fulfillment.Id,
                ["trackingInfoInput"] = tracking.DeepClone(),
                ["notifyCustomer"] = request.NotifyCustomer
            }, cancellationToken);
            ThrowIfUserErrors((result.FulfillmentTrackingInfoUpdate ?? result.FulfillmentTrackingInfoUpdateV2)?.UserErrors, "Takip bilgisi değişmedi");
        }

        if (Blank(request.Status) is { } status)
        {
            var result = await shopifyService.RunAsync<FulfillmentEventData>(companyId, ShopifyChatQueries.CreateFulfillmentEvent, new
            {
                fulfillmentEvent = new { fulfillmentId = fulfillment.Id, status = status.ToUpperInvariant() }
            }, true, cancellationToken);
            ThrowIfUserErrors(result.FulfillmentEventCreate?.UserErrors, hasTracking ? "Takip bilgisi değişti, kargo durumu değişmedi" : "Kargo durumu değişmedi");
        }

        return await ReadFulfillmentResultAsync(companyId, order, cancellationToken);
    }

    private static ShopifyChatFulfillment SelectFulfillment(ShopifyChatOrder order, int? number)
    {
        var active = order.Fulfillments.Where(item => !ClosedFulfillmentStatuses.Contains(item.Status ?? string.Empty)).ToList();
        if (number is { } wanted)
        {
            return active.FirstOrDefault(item => item.Number == wanted)
                ?? throw AppErrors.ShopifyInvalidRequest($"{order.Name} siparişinde {wanted} numaralı gönderi yok. Gönderiler: {DescribeFulfillments(active)}.");
        }

        return active.Count switch
        {
            1 => active[0],
            0 => throw AppErrors.ShopifyInvalidRequest($"{order.Name} henüz kargoya verilmemiş; önce kargoya verilmeli (shopify_fulfill_order)."),
            _ => throw AppErrors.ShopifyInvalidRequest(
                $"{order.Name} siparişinde birden çok gönderi var ({DescribeFulfillments(active)}); hangisi olduğunu kullanıcıya sorup fulfillmentNumber ver.")
        };
    }

    private async Task<ShopifyFulfillmentResult> ReadFulfillmentResultAsync(Guid companyId, ShopifyChatOrder order, CancellationToken cancellationToken)
    {
        var current = await FindOrderAsync(companyId, order.Id, cancellationToken) ?? order;
        return new ShopifyFulfillmentResult(current.Name ?? order.Id, current.FulfillmentStatus, current.Fulfillments);
    }

    private async Task<ShopifyChatOrder> RequireOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken)
        => await FindOrderAsync(companyId, orderNumber, cancellationToken)
            ?? throw AppErrors.ShopifyInvalidRequest($"{orderNumber} numaralı sipariş Shopify'da bulunamadı.");

    /// <summary>
    /// Gönderi mutation'ları eski sürümlerde V2 adıyla durur. Yeni adla denenir; Shopify adı tanımazsa istek çalışmadan reddedilir
    /// ve eski adla gönderilir.
    /// </summary>
    private async Task<T> RunWithLegacyNameAsync<T>(
        Guid companyId, Func<bool, string> query, Func<JsonObject> variables, CancellationToken cancellationToken) where T : class
    {
        try
        {
            return await shopifyService.RunAsync<T>(companyId, query(false), variables(), true, cancellationToken);
        }
        catch (AppException ex) when (ex.Message.Contains("doesn't exist", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("isn't a defined input type", StringComparison.OrdinalIgnoreCase))
        {
            return await shopifyService.RunAsync<T>(companyId, query(true), variables(), true, cancellationToken);
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Ortak
    // ══════════════════════════════════════════════════════════════

    /// <summary>Barkod ya da SKU ile tek varyant; bulunamaz ya da birden çok varyanta uyarsa açıklamalı hata.</summary>
    private async Task<(VariantNode Variant, string? Currency)> FindVariantAsync(Guid companyId, string code, CancellationToken cancellationToken)
    {
        var trimmed = code.Trim();
        var data = await shopifyService.RunAsync<VariantsData>(
            companyId, ShopifyChatQueries.VariantsByCode, new { query = $"barcode:{Quote(trimmed)} OR sku:{Quote(trimmed)}" }, false, cancellationToken);

        // Arama kodun bir parçasıyla da eşleşebilir; yalnız birebir aynı barkod / SKU alınır.
        var matches = (data.ProductVariants?.Nodes ?? [])
            .Where(variant => string.Equals(variant.Barcode?.Trim(), trimmed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(variant.Sku?.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return matches.Count switch
        {
            1 => (matches[0], Blank(data.Shop?.CurrencyCode)),
            0 => throw AppErrors.ShopifyInvalidRequest($"{trimmed}: bu barkod ya da ürün koduyla varyant bulunamadı. Ürünü shopify_get_stock ya da shopify_get_products ile arayıp doğru kodu kullan."),
            _ => throw AppErrors.ShopifyInvalidRequest(
                $"{trimmed} birden çok varyanta uyuyor ({string.Join(", ", matches.Select(DescribeVariant))}); her varyantı kendi barkoduyla ver.")
        };
    }

    private static List<T> RequireItems<T>(List<T>? items)
    {
        if (items is not { Count: > 0 })
            throw AppErrors.ShopifyInvalidRequest("Değişecek en az bir varyant (items) gönderilmelidir.");
        if (items.Count > MaxChangeItems)
            throw AppErrors.ShopifyInvalidRequest($"Tek seferde en çok {MaxChangeItems} varyant değiştirilir; isteği bölün.");
        return items;
    }

    private static string RequireCode(string? code)
        => string.IsNullOrWhiteSpace(code) ? throw AppErrors.ShopifyInvalidRequest("Her satırda barkod ya da ürün kodu (code) zorunludur.") : code.Trim();

    private static void RequireDistinctCodes(IEnumerable<(string Code, string? LocationId)> keys)
    {
        var duplicate = keys
            .GroupBy(key => (Code: key.Code.Trim().ToUpperInvariant(), LocationId: key.LocationId?.Trim()))
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw AppErrors.ShopifyInvalidRequest($"{duplicate.First().Code.Trim()} aynı istekte iki kez var; tek satıra indir.");
    }

    private static void ValidateTracking(string? trackingNumber, string? trackingLink)
    {
        if (string.IsNullOrWhiteSpace(trackingLink))
            return;
        if (string.IsNullOrWhiteSpace(trackingNumber))
            throw AppErrors.ShopifyInvalidRequest("Takip bağlantısı (trackingLink) yalnız takip numarasıyla (trackingNumber) birlikte verilir.");
        if (!Uri.TryCreate(trackingLink.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw AppErrors.ShopifyInvalidRequest("Takip bağlantısı http:// ya da https:// ile başlayan tam adres olmalıdır.");
    }

    private static JsonObject? BuildTracking(string? company, string? number, string? link)
    {
        var tracking = new JsonObject();
        if (Blank(company) is { } companyName)
            tracking["company"] = companyName;
        if (Blank(number) is { } trackingNumber)
            tracking["number"] = trackingNumber;
        if (Blank(link) is { } url && tracking.ContainsKey("number"))
            tracking["url"] = url;
        return tracking.Count == 0 ? null : tracking;
    }

    private static void ThrowIfUserErrors(List<UserError>? errors, string context)
    {
        if (errors is { Count: > 0 })
            throw AppErrors.ShopifyInvalidRequest($"{context}: {string.Join(" ", errors.Select(error => error.Message).Where(message => !string.IsNullOrWhiteSpace(message)))}");
    }

    private static int AvailableOf(InventoryLevelNode level)
        => (level.Quantities ?? []).FirstOrDefault(quantity => string.Equals(quantity.Name, "available", StringComparison.OrdinalIgnoreCase))?.Quantity ?? 0;

    private static string DescribeLevels(IEnumerable<InventoryLevelNode> levels)
        => string.Join(", ", levels.Select(level => $"{level.Location!.Name} (locationId {level.Location.Id}, stok {AvailableOf(level)})"));

    private static string DescribeVariant(VariantNode variant)
        => $"{variant.Product?.Title} {DefaultTitle(variant.Title)} — barkod {variant.Barcode ?? "-"}, SKU {variant.Sku ?? "-"}".Replace("  ", " ", StringComparison.Ordinal);

    private static string DescribeFulfillments(IEnumerable<ShopifyChatFulfillment> fulfillments)
        => string.Join(", ", fulfillments.Select(item => $"{item.Number}: {item.CargoCompany ?? "kargo"} {item.TrackingNumber ?? "takip no yok"}"));

    // Shopify tek varyantlı üründe varyant adını "Default Title" yazar.
    private static string? DefaultTitle(string? title)
        => string.IsNullOrWhiteSpace(title) || title.Trim() == "Default Title" ? null : title.Trim();

    private static string Quote(string value) => $"\"{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    private static string CleanOrderNumber(string? value) => value?.Trim().TrimStart('#').Trim() ?? string.Empty;

    private static string FormatSearchDate(DateTime value)
        => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static string FormatMoney(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    internal static decimal? ParseMoney(string? value)
        => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;

    internal static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
