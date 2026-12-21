using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed class ShopifyOrderService(IShopifyService shopifyService) : IShopifyOrderService
{
    private const string WriteOrdersScope = "write_orders";
    private const string DeliveredStatus = "DELIVERED";
    private const int MaxListPageSize = 25;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task<ShopifySiteOrder?> FindOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        var number = CleanNumber(orderNumber);
        if (number.Length == 0)
            return null;

        var data = await RunAsync<OrdersData>(
            companyId, ShopifyGraphQlQueries.SiteOrderByNumber,
            new { query = ShopifyGraphQlQueries.BuildOrderNumberSearchQuery(number) }, allowMutation: false, cancellationToken);

        // Arama numaranın bir parçasıyla da eşleşebilir; yalnız aynı numaralı sipariş alınır.
        return (data.Orders?.Nodes ?? [])
            .FirstOrDefault(o => string.Equals(CleanNumber(o.Name), number, StringComparison.OrdinalIgnoreCase)) is { } order
                ? ToOrder(order)
                : null;
    }

    /// <inheritdoc />
    public async Task<ShopifySiteOrderPage> ListUpdatedOrdersAsync(
        Guid companyId,
        DateTime updatedFromUtc,
        DateTime updatedToUtc,
        string? after,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var data = await RunAsync<OrderPageData>(
            companyId, ShopifyGraphQlQueries.SiteOrdersUpdated,
            new
            {
                first = Math.Clamp(pageSize, 1, MaxListPageSize),
                after = string.IsNullOrWhiteSpace(after) ? null : after.Trim(),
                query = ShopifyGraphQlQueries.BuildUpdatedSearchQuery(updatedFromUtc, updatedToUtc),
            },
            allowMutation: false, cancellationToken);

        var orders = (data.Orders?.Nodes ?? []).Select(ToOrder).ToList();
        var pageInfo = data.Orders?.PageInfo;
        return new ShopifySiteOrderPage(orders, pageInfo?.HasNextPage == true && orders.Count > 0, pageInfo?.EndCursor);
    }

    /// <inheritdoc />
    public async Task CancelOrderAsync(Guid companyId, string orderId, string staffNote, CancellationToken cancellationToken = default)
    {
        var data = await RunAsync<CancelData>(
            companyId, ShopifyGraphQlQueries.CancelOrderMutation, new { orderId, staffNote }, allowMutation: true, cancellationToken);

        if (data.OrderCancel?.OrderCancelUserErrors is { Count: > 0 } errors)
            throw new ShopifyRequestRejectedException(string.Join(" ", errors.Select(e => e.Message)));
        if (data.OrderCancel?.Job is null)
            throw new InvalidOperationException("Shopify sipariş iptali sonuç dönmedi.");
    }

    /// <inheritdoc />
    public async Task<bool> CanWriteOrdersAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var data = await RunAsync<ScopeData>(companyId, ShopifyGraphQlQueries.AccessScopes, new { }, allowMutation: false, cancellationToken);
        return (data.CurrentAppInstallation?.AccessScopes ?? [])
            .Any(s => string.Equals(s.Handle, WriteOrdersScope, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<T> RunAsync<T>(Guid companyId, string query, object variables, bool allowMutation, CancellationToken cancellationToken)
        where T : class
    {
        var data = await shopifyService.ExecuteGraphQlAsync(
            companyId, new GraphQlQueryRequest(query, JsonSerializer.SerializeToElement(variables, Json), allowMutation), cancellationToken);
        return data?.Deserialize<T>(Json) ?? throw new InvalidOperationException("Shopify boş cevap döndü.");
    }

    private static ShopifySiteOrder ToOrder(OrderNode order) => new(
        order.Id,
        CleanNumber(order.Name),
        order.ProcessedAt ?? order.CreatedAt,
        order.CancelledAt,
        order.DisplayFinancialStatus,
        order.DisplayFulfillmentStatus,
        Blank(order.SourceName),
        Blank(order.Email),
        Blank(order.ShippingAddress?.Phone) ?? Blank(order.Phone),
        Blank(order.Note),
        (order.PaymentGatewayNames ?? []).Select(Blank).OfType<string>().ToList(),
        ToAmount(order.CurrentTotalPriceSet),
        ToAmount(order.CurrentTotalTaxSet),
        ToAmount(order.TotalShippingPriceSet),
        order.ShippingAddress is { } address ? ToAddress(address) : null,
        (order.LineItems?.Nodes ?? []).Select(l => ToLine(l, order.TaxesIncluded)).ToList(),
        (order.Fulfillments ?? []).Select(ToPackage).ToList(),
        Blank(order.CurrencyCode));

    private static ShopifySiteOrderAddress ToAddress(AddressNode address) => new(
        Blank(address.Name),
        Blank(address.Phone),
        Blank($"{address.Address1} {address.Address2}"),
        Blank(address.City),
        Blank(address.Province),
        Blank(address.CountryCodeV2),
        Blank(address.Zip));

    private static ShopifySiteOrderLine ToLine(LineNode line, bool taxesIncluded)
    {
        var rate = (line.TaxLines ?? []).Sum(t => t.Rate ?? 0m);
        var unitPrice = ToAmount(line.DiscountedUnitPriceSet);
        return new ShopifySiteOrderLine(
            line.Id,
            Blank(line.Title),
            Blank(line.VariantTitle),
            Blank(line.Sku),
            line.CurrentQuantity,
            taxesIncluded ? unitPrice : Math.Round(unitPrice * (1 + rate), 2, MidpointRounding.AwayFromZero),
            rate * 100,
            Blank(line.Image?.Url));
    }

    private static ShopifySiteOrderPackage ToPackage(FulfillmentNode fulfillment)
    {
        var tracking = fulfillment.TrackingInfo?.FirstOrDefault(t => Blank(t.Number) is not null) ?? fulfillment.TrackingInfo?.FirstOrDefault();
        return new ShopifySiteOrderPackage(
            Blank(tracking?.Company), Blank(tracking?.Number), Blank(tracking?.Url), fulfillment.DisplayStatus == DeliveredStatus);
    }

    private static decimal ToAmount(MoneyBagNode? money)
        => decimal.TryParse(money?.ShopMoney?.Amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : 0m;

    private static string CleanNumber(string? value) => value?.Trim().TrimStart('#').Trim() ?? string.Empty;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record NodeList<T>(List<T>? Nodes);
    private sealed record OrdersData(NodeList<OrderNode>? Orders);
    private sealed record OrderPageData(OrderPage? Orders);
    private sealed record OrderPage(List<OrderNode>? Nodes, PageInfoNode? PageInfo);
    private sealed record PageInfoNode(bool HasNextPage, string? EndCursor);
    private sealed record OrderNode(
        string Id, string? Name, DateTimeOffset? CreatedAt, DateTimeOffset? ProcessedAt, DateTimeOffset? CancelledAt,
        string? DisplayFinancialStatus, string? DisplayFulfillmentStatus, string? SourceName, string? Email, string? Phone, string? Note,
        bool TaxesIncluded, List<string>? PaymentGatewayNames, MoneyBagNode? CurrentTotalPriceSet, MoneyBagNode? CurrentTotalTaxSet,
        MoneyBagNode? TotalShippingPriceSet, AddressNode? ShippingAddress, NodeList<LineNode>? LineItems, List<FulfillmentNode>? Fulfillments,
        string? CurrencyCode = null);
    private sealed record AddressNode(
        string? Name, string? Phone, string? Address1, string? Address2, string? City, string? Province, string? CountryCodeV2, string? Zip);
    private sealed record LineNode(
        string Id, string? Title, string? VariantTitle, string? Sku, int CurrentQuantity, MoneyBagNode? DiscountedUnitPriceSet,
        List<TaxLineNode>? TaxLines, ImageNode? Image);
    private sealed record TaxLineNode(decimal? Rate);
    private sealed record ImageNode(string? Url);
    private sealed record FulfillmentNode(string? DisplayStatus, List<TrackingNode>? TrackingInfo);
    private sealed record TrackingNode(string? Number, string? Url, string? Company);
    private sealed record MoneyBagNode(MoneyNode? ShopMoney);
    private sealed record MoneyNode(string? Amount);

    private sealed record CancelData(CancelPayload? OrderCancel);
    private sealed record CancelPayload(JobNode? Job, List<UserError>? OrderCancelUserErrors);
    private sealed record JobNode(string Id, bool Done);
    private sealed record UserError(string? Message, string? Code);

    private sealed record ScopeData(AppInstallation? CurrentAppInstallation);
    private sealed record AppInstallation(List<ScopeNode>? AccessScopes);
    private sealed record ScopeNode(string? Handle);
}
