#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed class ShopifyOrderDetailService(IShopifyService shopifyService) : IShopifyOrderDetailService
{
    /// <summary>Shopify sayıyı kesin verdi; büyük mağazada "en az" (AT_LEAST) dönebilir.</summary>
    private const string ExactPrecision = "EXACT";

    /// <inheritdoc />
    public async Task<string?> GetCustomerIdAsync(Guid companyId, string orderId, CancellationToken cancellationToken = default)
    {
        var data = await shopifyService.QueryAsync<OrderData<CustomerOrderNode>>(
            companyId, ShopifyOrderDetailQueries.OrderCustomer, new { id = orderId }, cancellationToken);
        return Blank(data.Order?.Customer?.Id);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ShopifyOrderLineProduct>> GetLineProductsAsync(
        Guid companyId, string orderId, CancellationToken cancellationToken = default)
    {
        var data = await shopifyService.QueryAsync<OrderData<LinesOrderNode>>(
            companyId, ShopifyOrderDetailQueries.OrderLineProducts, new { id = orderId }, cancellationToken);
        return (data.Order?.LineItems?.Nodes ?? [])
            .Where(line => Blank(line.Id) is not null)
            .Select(line => new ShopifyOrderLineProduct(
                line.Id!, Blank(line.Product?.Id), Blank(line.Variant?.Id), Blank(line.Product?.ProductType)))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetTagsAsync(Guid companyId, string orderId, CancellationToken cancellationToken = default)
    {
        var data = await shopifyService.QueryAsync<OrderData<TagsOrderNode>>(
            companyId, ShopifyOrderDetailQueries.OrderTags, new { id = orderId }, cancellationToken);
        return (data.Order?.Tags ?? []).Select(Blank).OfType<string>().ToList();
    }

    /// <inheritdoc />
    public async Task AddTagsAsync(Guid companyId, string orderId, IReadOnlyCollection<string> tags, CancellationToken cancellationToken = default)
    {
        if (tags.Count == 0)
            return;

        var data = await shopifyService.MutateAsync<TagsAddData>(
            companyId, ShopifyOrderDetailQueries.TagsAdd, new { id = orderId, tags }, cancellationToken);
        ThrowIfRejected(data.TagsAdd?.UserErrors);
    }

    /// <inheritdoc />
    public async Task RemoveTagsAsync(Guid companyId, string orderId, IReadOnlyCollection<string> tags, CancellationToken cancellationToken = default)
    {
        if (tags.Count == 0)
            return;

        var data = await shopifyService.MutateAsync<TagsRemoveData>(
            companyId, ShopifyOrderDetailQueries.TagsRemove, new { id = orderId, tags }, cancellationToken);
        ThrowIfRejected(data.TagsRemove?.UserErrors);
    }

    /// <inheritdoc />
    public async Task<int?> CountOrdersAsync(Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default)
    {
        var data = await shopifyService.QueryAsync<OrdersCountData>(
            companyId, ShopifyOrderDetailQueries.OrdersCount,
            new { query = ShopifyOrderDetailQueries.OrderCountSearch(startUtc, endUtc) }, cancellationToken);
        return data.OrdersCount is { Precision: ExactPrecision } count ? count.Count : null;
    }

    private static void ThrowIfRejected(List<UserError>? errors)
    {
        if (errors is { Count: > 0 })
            throw new ShopifyRequestRejectedException(string.Join(" ", errors.Select(e => e.Message).OfType<string>()));
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record OrderData<T>(T? Order);
    private sealed record CustomerOrderNode(IdNode? Customer);
    private sealed record TagsOrderNode(List<string>? Tags);
    private sealed record LinesOrderNode(NodeList<LineNode>? LineItems);
    private sealed record NodeList<T>(List<T>? Nodes);
    private sealed record LineNode(string? Id, ProductNode? Product, IdNode? Variant);
    private sealed record ProductNode(string? Id, string? ProductType);
    private sealed record IdNode(string? Id);

    private sealed record TagsAddData(TagsPayload? TagsAdd);
    private sealed record TagsRemoveData(TagsPayload? TagsRemove);
    private sealed record TagsPayload(List<UserError>? UserErrors);
    private sealed record UserError(string? Message);

    private sealed record OrdersCountData(CountNode? OrdersCount);
    private sealed record CountNode(int Count, string? Precision);
}
