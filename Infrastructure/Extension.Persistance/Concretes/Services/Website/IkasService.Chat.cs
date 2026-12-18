using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// AI Sohbet için İkas yazma işlemleri: barkod / ürün koduyla stok ve fiyat değiştirme, siparişi kargoya verme ve paket
/// durumu güncelleme.
/// </summary>
public partial class IkasService
{
    private const int MaxChatUpdateItems = 20;

    /// <summary>
    /// Sohbetten atanabilen paket durumları. İptal ve iade para hareketi doğurduğu için bu yoldan yapılmaz.
    /// </summary>
    private static readonly OrderPackageFulfillStatusEnum[] AssignablePackageStatuses =
    [
        OrderPackageFulfillStatusEnum.READY_FOR_SHIPMENT,
        OrderPackageFulfillStatusEnum.FULFILLED,
        OrderPackageFulfillStatusEnum.DELIVERED,
        OrderPackageFulfillStatusEnum.UNABLE_TO_DELIVER
    ];

    private static readonly HashSet<OrderStatusEnum> NotShippableStatuses =
    [
        OrderStatusEnum.CANCELLED,
        OrderStatusEnum.REFUNDED,
        OrderStatusEnum.DRAFT
    ];

    /// <summary>
    /// Varyantların depo stoğunu yeni toplam adede çeker.
    /// </summary>
    public async Task<List<IkasStockChangeResult>> ChangeVariantStocksAsync(Guid companyId, IkasStockChangeRequest request, CancellationToken cancellationToken = default)
    {
        ValidateStockChange(request);

        var items = request.Items!;
        var variants = await ResolveVariantsByCodeAsync(companyId, items.Select(item => item.Code!.Trim()).ToList(), cancellationToken);
        var locations = await GetStockLocationsAsync(companyId, cancellationToken);

        var changes = items.Select(item =>
        {
            var code = item.Code!.Trim();
            return (Code: code, Match: variants[code], Location: ResolveStockLocation(item.StockLocationId, locations), Quantity: item.Quantity!.Value);
        }).ToList();

        var isAccepted = await UpdateStocksAsync(
            companyId,
            new UpdateIkasStockRequest(changes
                .Select(change => new UpdateIkasStockItem(change.Match.Product.Id, change.Match.Variant.Id, change.Location.Id, change.Quantity))
                .ToList()),
            cancellationToken);

        return changes.Select(change => new IkasStockChangeResult(
            change.Match.Product.Name,
            change.Match.Variant.Sku,
            change.Code,
            change.Location.Name,
            change.Match.Variant.Stocks.Where(stock => stock.StockLocationId == change.Location.Id).Sum(stock => stock.StockCount),
            change.Quantity,
            isAccepted)).ToList();
    }

    /// <summary>
    /// Varyant fiyatlarını değiştirir. saveVariantPrices gönderilmeyen fiyatı boşalttığı için verilmeyen alanlar mevcut
    /// değeriyle yeniden gönderilir.
    /// </summary>
    public async Task<List<IkasPriceChangeResult>> ChangeVariantPricesAsync(Guid companyId, IkasPriceChangeRequest request, CancellationToken cancellationToken = default)
    {
        ValidatePriceChange(request);

        var items = request.Items!;
        var variants = await ResolveVariantsByCodeAsync(companyId, items.Select(item => item.Code!.Trim()).ToList(), cancellationToken);
        var changes = items.Select(item =>
        {
            var code = item.Code!.Trim();
            if (item.SellPrice is null && item.DiscountPrice is null && !item.RemoveDiscount)
                throw AppErrors.IkasUpdateValueRequired(code);

            var (product, variant) = variants[code];
            var sellPrice = item.SellPrice ?? variant.SellPrice ?? throw AppErrors.IkasUpdateValueRequired(code);
            var discountPrice = item.RemoveDiscount ? null : item.DiscountPrice ?? variant.DiscountPrice;

            if (sellPrice <= 0 || discountPrice < 0)
                throw AppErrors.IkasNegativeValueNotAllowed;
            if (discountPrice > 0 && discountPrice >= sellPrice)
                throw AppErrors.IkasInvalidDiscountPrice(code);

            return (Code: code, Product: product, Variant: variant, SellPrice: sellPrice, DiscountPrice: discountPrice);
        }).ToList();

        var isAccepted = await UpdateVariantPricesAsync(
            companyId,
            new UpdateIkasVariantPricesRequest(changes
                .Select(change => new UpdateIkasVariantPriceItem(
                    change.Product.Id,
                    change.Variant.Id,
                    change.SellPrice,
                    change.DiscountPrice,
                    change.Variant.BuyPrice,
                    change.Variant.Currency))
                .ToList()),
            cancellationToken);

        return changes.Select(change => new IkasPriceChangeResult(
            change.Product.Name,
            change.Variant.Sku,
            change.Code,
            change.Variant.Currency,
            change.Variant.SellPrice,
            change.Variant.DiscountPrice,
            change.SellPrice,
            change.DiscountPrice,
            isAccepted)).ToList();
    }

    /// <summary>
    /// Siparişin gönderilmeyi bekleyen bütün satırlarını tek pakette kargoya verildi yapar.
    /// </summary>
    public async Task<IkasShipmentResult> FulfillOrderAsync(Guid companyId, IkasFulfillOrderRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var order = await GetShippableOrderAsync(companyId, request.OrderNumber, cancellationToken);
        var lines = order.OrderLineItems
            .Where(line => line.Status is OrderLineItemStatusEnum.UNFULFILLED or OrderLineItemStatusEnum.CREATED && line.Quantity > 0)
            .Select(line => new { orderLineItemId = line.Id, quantity = line.Quantity })
            .ToList();

        if (lines.Count == 0)
            throw AppErrors.IkasNothingToFulfill(order.OrderNumber);

        var input = new Dictionary<string, object>
        {
            ["orderId"] = order.Id,
            ["lines"] = lines,
            ["sendNotificationToCustomer"] = request.NotifyCustomer
        };
        AddTrackingInfo(input, "trackingInfoDetail", request.CargoCompany, request.TrackingNumber, request.TrackingLink, request.NotifyCustomer);

        return await ExecuteWithLogContextAsync(companyId, "ikas_fulfill_order", async () =>
        {
            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasFulfillOrderData>>(
                companyId, IkasGraphQlQueries.FulfillOrderMutation, new { input }, cancellationToken);

            return MapToShipmentResult(order.OrderNumber, response?.Data?.FulfillOrder);
        });
    }

    /// <summary>
    /// Siparişin var olan paketinin durumunu değiştirir; kargo bilgisi verilirse pakete yazılır.
    /// </summary>
    public async Task<IkasShipmentResult> UpdatePackageStatusAsync(Guid companyId, IkasUpdatePackageStatusRequest request, CancellationToken cancellationToken = default)
    {
        var status = ValidatePackageStatusRequest(request);

        var order = await GetShippableOrderAsync(companyId, request.OrderNumber, cancellationToken);
        var package = ResolvePackage(order, request.PackageNumber);

        var packageInput = new Dictionary<string, object>
        {
            ["packageId"] = package.Id,
            ["status"] = status.ToString()
        };
        AddTrackingInfo(packageInput, "trackingInfo", request.CargoCompany, request.TrackingNumber, request.TrackingLink, request.NotifyCustomer);

        var input = new { orderId = order.Id, packages = new[] { packageInput } };

        return await ExecuteWithLogContextAsync(companyId, "ikas_update_package_status", async () =>
        {
            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasUpdatePackageStatusData>>(
                companyId, IkasGraphQlQueries.UpdateOrderPackageStatusMutation, new { input }, cancellationToken);

            return MapToShipmentResult(order.OrderNumber, response?.Data?.UpdateOrderPackageStatus);
        });
    }

    // ── Onay kapısı da kullanır: ikas'a sormadan görülen hatalar (AI Sohbet'te kullanıcıdan boşuna onay istenmesin) ──

    internal static void ValidateStockChange(IkasStockChangeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        ValidateChatItems(items.Select(item => item.Code).ToList());
        foreach (var item in items)
        {
            if (item.Quantity is null)
                throw AppErrors.IkasUpdateValueRequired(item.Code!.Trim());
            if (item.Quantity < 0)
                throw AppErrors.IkasNegativeValueNotAllowed;
        }
    }

    /// <summary>Verilen değerlerin kendi içindeki hatası; mevcut fiyatla karşılaştırma değişiklik sırasında yapılır.</summary>
    internal static void ValidatePriceChange(IkasPriceChangeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        ValidateChatItems(items.Select(item => item.Code).ToList());
        foreach (var item in items)
        {
            var code = item.Code!.Trim();
            if (item.SellPrice is null && item.DiscountPrice is null && !item.RemoveDiscount)
                throw AppErrors.IkasUpdateValueRequired(code);
            if (item.SellPrice <= 0 || item.DiscountPrice < 0)
                throw AppErrors.IkasNegativeValueNotAllowed;
            if (!item.RemoveDiscount && item.DiscountPrice > 0 && item.DiscountPrice >= item.SellPrice)
                throw AppErrors.IkasInvalidDiscountPrice(code);
        }
    }

    internal static OrderPackageFulfillStatusEnum ValidatePackageStatusRequest(IkasUpdatePackageStatusRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!Enum.TryParse<OrderPackageFulfillStatusEnum>(request.Status?.Trim(), ignoreCase: true, out var status) || !AssignablePackageStatuses.Contains(status))
            throw AppErrors.IkasInvalidPackageStatus(request.Status, string.Join(", ", AssignablePackageStatuses));
        if (NormalizeOptional(request.OrderNumber) is null)
            throw AppErrors.IkasOrderNumberRequired;

        return status;
    }

    internal static void ValidateFulfillRequest(IkasFulfillOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (NormalizeOptional(request.OrderNumber) is null)
            throw AppErrors.IkasOrderNumberRequired;
    }

    private static void ValidateChatItems(List<string?> codes)
    {
        if (codes.Count == 0)
            throw AppErrors.IkasUpdateItemsRequired;
        if (codes.Count > MaxChatUpdateItems)
            throw AppErrors.IkasTooManyUpdateItems(MaxChatUpdateItems);
        if (codes.Any(string.IsNullOrWhiteSpace))
            throw AppErrors.IkasUpdateCodeRequired;
    }

    /// <summary>
    /// Her kodu hem barkod hem SKU olarak arar; kod tek bir varyantı göstermiyorsa yanlış ürün değişmesin diye hata verir.
    /// </summary>
    private async Task<Dictionary<string, (IkasProductDetailResponse Product, IkasVariantResponse Variant)>> ResolveVariantsByCodeAsync(
        Guid companyId, List<string> codes, CancellationToken cancellationToken)
    {
        var byBarcode = await GetProductsByBarcodesAsync(companyId, codes, cancellationToken);
        var bySku = await GetProductsBySkusAsync(companyId, codes, cancellationToken);

        var variants = byBarcode
            .Concat(bySku)
            .SelectMany(product => product.Variants.Select(variant => (Product: product, Variant: variant)))
            .DistinctBy(match => match.Variant.Id)
            .ToList();

        var resolved = new Dictionary<string, (IkasProductDetailResponse Product, IkasVariantResponse Variant)>(StringComparer.Ordinal);
        foreach (var code in codes.Distinct(StringComparer.Ordinal))
        {
            var matches = variants
                .Where(match => match.Variant.Barcodes.Any(barcode => string.Equals(barcode?.Trim(), code, StringComparison.OrdinalIgnoreCase))
                    || string.Equals(match.Variant.Sku?.Trim(), code, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count != 1)
                throw AppErrors.IkasVariantNotResolved(code, matches.Count);

            resolved[code] = matches[0];
        }

        return resolved;
    }

    private static IkasStockLocationResponse ResolveStockLocation(string? stockLocationId, List<IkasStockLocationResponse> locations)
    {
        var requestedId = NormalizeOptional(stockLocationId);
        var location = requestedId is null
            ? locations.Count == 1 ? locations[0] : null
            : locations.FirstOrDefault(candidate => candidate.Id == requestedId);

        return location ?? throw AppErrors.IkasStockLocationNotResolved(
            string.Join(", ", locations.Select(candidate => $"{candidate.Name} ({candidate.Id})")));
    }

    private async Task<IkasOrder> GetShippableOrderAsync(Guid companyId, string? orderNumber, CancellationToken cancellationToken)
    {
        var number = NormalizeOptional(orderNumber) ?? throw AppErrors.IkasOrderNumberRequired;
        var order = (await GetOrderByOrderNumberAsync(companyId, number, cancellationToken)).FirstOrDefault()
            ?? throw AppErrors.IkasOrderNotFound(number);

        return NotShippableStatuses.Contains(order.Status)
            ? throw AppErrors.IkasOrderNotShippable(number, order.Status.ToString())
            : order;
    }

    private static IkasOrderPackage ResolvePackage(IkasOrder order, string? packageNumber)
    {
        var requestedNumber = NormalizeOptional(packageNumber);
        var package = requestedNumber is null
            ? order.OrderPackages.Count == 1 ? order.OrderPackages[0] : null
            : order.OrderPackages.FirstOrDefault(candidate => candidate.OrderPackageNumber?.Trim() == requestedNumber);

        return package ?? throw AppErrors.IkasPackageNotResolved(order.OrderPackages.Count == 0
            ? "paket yok, önce sipariş kargoya verilmeli"
            : string.Join(", ", order.OrderPackages.Select(candidate => candidate.OrderPackageNumber)));
    }

    // Boş alanlar hiç gönderilmez; var olan takip bilgisi boş değerle ezilmez.
    private static void AddTrackingInfo(
        Dictionary<string, object> input, string fieldName, string? cargoCompany, string? trackingNumber, string? trackingLink, bool notifyCustomer)
    {
        var tracking = new Dictionary<string, object>();
        if (NormalizeOptional(cargoCompany) is { } company) tracking["cargoCompany"] = company;
        if (NormalizeOptional(trackingNumber) is { } number) tracking["trackingNumber"] = number;
        if (NormalizeOptional(trackingLink) is { } link) tracking["trackingLink"] = link;

        if (tracking.Count == 0)
            return;

        tracking["isSendNotification"] = notifyCustomer;
        input[fieldName] = tracking;
    }

    private static IkasShipmentResult MapToShipmentResult(string orderNumber, IkasOrder? order) =>
        new(
            orderNumber,
            order?.OrderPackageStatus,
            (order?.OrderPackages ?? [])
                .Select(package => new IkasShipmentPackage(
                    package.OrderPackageNumber,
                    package.OrderPackageFulfillStatus?.ToString(),
                    package.TrackingInfo?.CargoCompany,
                    package.TrackingInfo?.TrackingNumber,
                    package.TrackingInfo?.TrackingLink))
                .ToList(),
            order is not null);

    private sealed record IkasFulfillOrderData(IkasOrder? FulfillOrder);

    private sealed record IkasUpdatePackageStatusData(IkasOrder? UpdateOrderPackageStatus);
}
