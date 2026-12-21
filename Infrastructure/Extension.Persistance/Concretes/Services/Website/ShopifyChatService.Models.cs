using System;
using System.Collections.Generic;
using System.Linq;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// <see cref="ShopifyChatService"/> sorgularının cevap modelleri (<c>ShopifyChatQueries</c>) ve sohbet kayıtlarına çevrilmeleri.
/// Alan adları Shopify'dakiyle aynıdır (camelCase, <c>ShopifyGraphQlRunner.Json</c>).
/// </summary>
public sealed partial class ShopifyChatService
{
    // ── Ortak ──

    private sealed record Connection<T>(List<T>? Nodes, PageInfo? PageInfo);

    private sealed record PageInfo(bool HasNextPage, string? EndCursor);

    private sealed record Money(string? Amount, string? CurrencyCode);

    private sealed record MoneyBag(Money? ShopMoney);

    private sealed record UserError(List<string>? Field, string? Message, string? Code);

    private sealed record MutationPayload(List<UserError>? UserErrors);

    // ── Sipariş ──

    private sealed record OrderData(OrderNode? Order);

    private sealed record OrdersData(Connection<OrderNode>? Orders);

    private sealed record SalesData(Connection<OrderNode>? Orders);

    private sealed record CountData(OrderCount? OrdersCount);

    private sealed record OrderCount(int Count, string? Precision);

    private sealed record OrderNode(
        string Id,
        string? Name,
        DateTimeOffset? CreatedAt,
        DateTimeOffset? CancelledAt,
        string? CancelReason,
        bool Test,
        string? DisplayFinancialStatus,
        string? DisplayFulfillmentStatus,
        List<string>? PaymentGatewayNames,
        string? SourceName,
        string? Email,
        string? Phone,
        string? Note,
        List<string>? Tags,
        List<string>? DiscountCodes,
        string? CurrencyCode,
        MoneyBag? TotalPriceSet,
        MoneyBag? CurrentTotalPriceSet,
        MoneyBag? SubtotalPriceSet,
        MoneyBag? TotalShippingPriceSet,
        MoneyBag? TotalTaxSet,
        MoneyBag? TotalDiscountsSet,
        MoneyBag? TotalRefundedSet,
        ShippingLineNode? ShippingLine,
        CustomerNode? Customer,
        AddressNode? ShippingAddress,
        AddressNode? BillingAddress,
        Connection<LineItemNode>? LineItems,
        List<FulfillmentNode>? Fulfillments);

    private sealed record ShippingLineNode(string? Title);

    private sealed record CustomerNode(string? DisplayName, EmailNode? DefaultEmailAddress, PhoneNode? DefaultPhoneNumber);

    private sealed record EmailNode(string? EmailAddress);

    private sealed record PhoneNode(string? PhoneNumber);

    private sealed record AddressNode(
        string? Name, string? Company, string? Address1, string? Address2, string? City, string? Province, string? Zip, string? CountryCodeV2, string? Phone);

    private sealed record LineItemNode(
        string? Name,
        string? VariantTitle,
        string? Sku,
        int? Quantity,
        int? CurrentQuantity,
        BarcodeNode? Variant,
        MoneyBag? OriginalUnitPriceSet,
        MoneyBag? DiscountedUnitPriceSet);

    private sealed record BarcodeNode(string? Barcode);

    private sealed record FulfillmentNode(string Id, string? Status, string? DisplayStatus, DateTimeOffset? CreatedAt, List<TrackingNode>? TrackingInfo);

    private sealed record TrackingNode(string? Company, string? Number, string? Url);

    // ── Depo, varyant, stok, fiyat ──

    private sealed record LocationsData(Connection<LocationNode>? Locations);

    private sealed record LocationNode(string Id, string? Name, bool IsActive, bool FulfillsOnlineOrders, CityNode? Address);

    private sealed record CityNode(string? City);

    private sealed record VariantsData(ShopNode? Shop, Connection<VariantNode>? ProductVariants);

    private sealed record ShopNode(string? CurrencyCode);

    private sealed record VariantNode(
        string Id, string? Title, string? Sku, string? Barcode, string? Price, string? CompareAtPrice, ProductNode? Product, InventoryItemNode? InventoryItem);

    private sealed record ProductNode(string Id, string? Title);

    private sealed record InventoryItemNode(string Id, bool Tracked, Connection<InventoryLevelNode>? InventoryLevels);

    private sealed record InventoryLevelNode(LocationRef? Location, List<QuantityNode>? Quantities);

    private sealed record LocationRef(string Id, string Name);

    private sealed record QuantityNode(string? Name, int Quantity);

    private sealed record StockData(StockPayload? InventorySetQuantities);

    private sealed record StockPayload(IdNode? InventoryAdjustmentGroup, List<UserError>? UserErrors);

    private sealed record IdNode(string? Id);

    private sealed record PriceData(MutationPayload? ProductVariantsBulkUpdate);

    // ── Gönderi ──

    private sealed record FulfillmentOrdersData(FulfillmentOrdersOwner? Order);

    private sealed record FulfillmentOrdersOwner(Connection<FulfillmentOrderNode>? FulfillmentOrders);

    private sealed record FulfillmentOrderNode(string Id, string? Status, List<SupportedAction>? SupportedActions);

    private sealed record SupportedAction(string? Action);

    private sealed record CreateFulfillmentData(MutationPayload? FulfillmentCreate, MutationPayload? FulfillmentCreateV2);

    private sealed record UpdateTrackingData(MutationPayload? FulfillmentTrackingInfoUpdate, MutationPayload? FulfillmentTrackingInfoUpdateV2);

    private sealed record FulfillmentEventData(MutationPayload? FulfillmentEventCreate);

    // ══════════════════════════════════════════════════════════════
    // Sohbet kayıtlarına çevirme
    // ══════════════════════════════════════════════════════════════

    private static ShopifyChatOrder ToChatOrder(OrderNode order)
    {
        var fulfillments = (order.Fulfillments ?? [])
            .OrderBy(fulfillment => fulfillment.CreatedAt ?? DateTimeOffset.MaxValue)
            .Select((fulfillment, index) =>
            {
                var tracking = (fulfillment.TrackingInfo ?? []).FirstOrDefault(info => !string.IsNullOrWhiteSpace(info.Number))
                    ?? (fulfillment.TrackingInfo ?? []).FirstOrDefault();
                return new ShopifyChatFulfillment(
                    index + 1,
                    fulfillment.Id,
                    fulfillment.Status,
                    fulfillment.DisplayStatus,
                    fulfillment.CreatedAt,
                    Blank(tracking?.Company),
                    Blank(tracking?.Number),
                    Blank(tracking?.Url));
            })
            .ToList();

        // Kartta son geçerli gönderinin takip bilgisi gösterilir.
        var shipment = fulfillments.LastOrDefault(item => item.TrackingNumber is not null && !ClosedFulfillmentStatuses.Contains(item.Status ?? string.Empty))
            ?? fulfillments.LastOrDefault(item => item.TrackingNumber is not null);

        return new ShopifyChatOrder(
            order.Id,
            order.Name,
            order.CreatedAt,
            order.CancelledAt,
            order.CancelReason,
            order.DisplayFinancialStatus,
            order.DisplayFulfillmentStatus,
            AmountOf(order.TotalPriceSet),
            AmountOf(order.CurrentTotalPriceSet),
            AmountOf(order.SubtotalPriceSet),
            AmountOf(order.TotalShippingPriceSet),
            AmountOf(order.TotalTaxSet),
            AmountOf(order.TotalDiscountsSet),
            AmountOf(order.TotalRefundedSet),
            Blank(order.TotalPriceSet?.ShopMoney?.CurrencyCode) ?? Blank(order.CurrencyCode),
            Blank(order.Customer?.DisplayName) ?? Blank(order.ShippingAddress?.Name) ?? Blank(order.BillingAddress?.Name),
            Blank(order.Email) ?? Blank(order.Customer?.DefaultEmailAddress?.EmailAddress),
            Blank(order.Phone) ?? Blank(order.Customer?.DefaultPhoneNumber?.PhoneNumber) ?? Blank(order.ShippingAddress?.Phone),
            Blank(order.SourceName),
            Blank(order.ShippingLine?.Title),
            NonEmpty(order.PaymentGatewayNames),
            NonEmpty(order.DiscountCodes),
            NonEmpty(order.Tags),
            Blank(order.Note),
            shipment?.CargoCompany,
            shipment?.TrackingNumber,
            shipment?.TrackingUrl,
            ToChatAddress(order.ShippingAddress),
            ToChatAddress(order.BillingAddress),
            (order.LineItems?.Nodes ?? []).Select(ToChatLine).ToList(),
            fulfillments);
    }

    private static ShopifyChatOrderLine ToChatLine(LineItemNode line) => new(
        Blank(line.Name),
        DefaultTitle(line.VariantTitle),
        Blank(line.Sku),
        Blank(line.Variant?.Barcode),
        line.Quantity ?? line.CurrentQuantity ?? 0,
        line.CurrentQuantity,
        AmountOf(line.DiscountedUnitPriceSet) ?? AmountOf(line.OriginalUnitPriceSet),
        AmountOf(line.OriginalUnitPriceSet));

    private static ShopifyChatOrderAddress? ToChatAddress(AddressNode? address)
        => address is null
            ? null
            : new ShopifyChatOrderAddress(
                Blank(address.Name),
                Blank(address.Company),
                Blank(string.Join(" ", new[] { address.Address1, address.Address2 }.Where(part => !string.IsNullOrWhiteSpace(part)))),
                Blank(address.Province),
                Blank(address.City),
                Blank(address.Zip),
                Blank(address.CountryCodeV2),
                Blank(address.Phone));

    private static ShopifySalesOrder ToSalesOrder(OrderNode order) => new(
        order.Id,
        order.Name,
        order.CreatedAt,
        order.CancelledAt is not null,
        order.Test,
        order.DisplayFinancialStatus,
        order.DisplayFulfillmentStatus,
        Blank(order.SourceName),
        Blank(order.ShippingLine?.Title),
        order.PaymentGatewayNames ?? [],
        order.DiscountCodes ?? [],
        order.Tags ?? [],
        Blank(order.TotalPriceSet?.ShopMoney?.CurrencyCode) ?? Blank(order.CurrencyCode),
        AmountOf(order.TotalPriceSet) ?? 0m,
        AmountOf(order.CurrentTotalPriceSet) ?? AmountOf(order.TotalPriceSet) ?? 0m,
        AmountOf(order.TotalShippingPriceSet) ?? 0m,
        AmountOf(order.TotalTaxSet) ?? 0m,
        (order.LineItems?.Nodes ?? [])
            .Select(line => new ShopifySalesOrderLine(Blank(line.Name), Blank(line.Sku), line.CurrentQuantity ?? line.Quantity ?? 0))
            .ToList());

    private static decimal? AmountOf(MoneyBag? money) => ParseMoney(money?.ShopMoney?.Amount);

    private static List<string>? NonEmpty(List<string>? values)
        => values?.Where(value => !string.IsNullOrWhiteSpace(value)).ToList() is { Count: > 0 } list ? list : null;
}
