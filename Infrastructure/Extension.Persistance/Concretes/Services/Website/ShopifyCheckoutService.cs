#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed class ShopifyCheckoutService(IShopifyService shopifyService, ILogger<ShopifyCheckoutService> logger) : IShopifyCheckoutService
{
    private const string CustomerGidPrefix = "gid://shopify/Customer/";
    private const string SubscribedState = "SUBSCRIBED";

    /// <summary>Shopify'ın sayfa üst sınırı.</summary>
    private const int PageSize = 250;

    /// <summary>Bir okumada en çok 5.000 kayıt.</summary>
    private const int MaxPages = 20;

    /// <inheritdoc />
    public async Task<IReadOnlyList<ShopifyCheckout>> GetAbandonedCheckoutsAsync(
        Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default)
    {
        var query = ShopifyCheckoutQueries.AbandonedSearch(startUtc, endUtc);
        var checkouts = new Dictionary<string, ShopifyCheckout>(StringComparer.Ordinal);
        string? after = null;
        for (var page = 1; page <= MaxPages; page++)
        {
            var data = await shopifyService.QueryAsync<CheckoutsData>(
                companyId, ShopifyCheckoutQueries.AbandonedCheckouts, new { first = PageSize, after, query }, cancellationToken);
            foreach (var node in data.AbandonedCheckouts?.Nodes ?? [])
            {
                if (ToCheckout(node) is { } checkout)
                    checkouts.TryAdd(checkout.Id, checkout);
            }

            after = data.AbandonedCheckouts?.PageInfo?.EndCursor;
            if (data.AbandonedCheckouts?.PageInfo?.HasNextPage != true || after is null)
                break;
        }

        return checkouts.Values
            .Where(c => c.CompletedAt is null && c.CreatedAt >= startUtc && c.CreatedAt <= endUtc)
            .OrderByDescending(c => c.CreatedAt)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<ShopifyCheckout?> GetCheckoutAsync(Guid companyId, string checkoutId, CancellationToken cancellationToken = default)
    {
        var id = NumericId(checkoutId);
        if (id is null)
            return null;

        var variables = new { query = ShopifyCheckoutQueries.IdSearch(id) };
        CheckoutsData data;
        try
        {
            data = await shopifyService.QueryAsync<CheckoutsData>(companyId, ShopifyCheckoutQueries.CheckoutById(withUrl: true), variables, cancellationToken);
        }
        catch (AppException ex)
        {
            // Devam adresi korumalı müşteri bilgisi izni ister; izin yoksa adressiz okunur, SMS mağaza adresiyle gider.
            logger.LogWarning(ex, "Shopify ödeme devam adresi okunamadı, adressiz okunuyor. CompanyId={CompanyId}", companyId);
            data = await shopifyService.QueryAsync<CheckoutsData>(companyId, ShopifyCheckoutQueries.CheckoutById(withUrl: false), variables, cancellationToken);
        }

        return (data.AbandonedCheckouts?.Nodes ?? []).Select(ToCheckout).FirstOrDefault(c => c?.Id == id);
    }

    /// <inheritdoc />
    public async Task<bool> HasOrderAfterAsync(
        Guid companyId, string? customerId, string? email, DateTime afterUtc, CancellationToken cancellationToken = default)
    {
        var customer = NumericId(customerId);
        if (customer is null && string.IsNullOrWhiteSpace(email))
            return false;

        var data = await shopifyService.QueryAsync<OrdersData>(
            companyId, ShopifyCheckoutQueries.Orders, new { query = ShopifyCheckoutQueries.OrdersAfterSearch(customer, email, afterUtc) }, cancellationToken);
        return (data.Orders?.Nodes ?? []).Any(o => o.CancelledAt is null);
    }

    /// <inheritdoc />
    public async Task<bool> HasSmsConsentAsync(Guid companyId, string customerId, CancellationToken cancellationToken = default)
    {
        if (NumericId(customerId) is not { } id)
            return false;

        var data = await shopifyService.QueryAsync<CustomerData>(
            companyId, ShopifyCheckoutQueries.CustomerSmsConsent, new { id = CustomerGidPrefix + id }, cancellationToken);
        return data.Customer?.DefaultPhoneNumber?.MarketingState == SubscribedState;
    }

    /// <inheritdoc />
    public async Task<string?> GetStoreUrlAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var data = await shopifyService.QueryAsync<ShopData>(companyId, ShopifyCheckoutQueries.StoreUrl, new { }, cancellationToken);
        return Blank(data.Shop?.PrimaryDomain?.Url)?.TrimEnd('/');
    }

    /// <summary>Gid'in ("gid://shopify/Customer/123") ya da numaranın ("#123") sayısal bölümü.</summary>
    internal static string? NumericId(string? value)
    {
        var text = Blank(value)?.TrimStart('#');
        if (text is null)
            return null;

        var id = text[(text.LastIndexOf('/') + 1)..];
        return id.Length > 0 && id.All(char.IsAsciiDigit) ? id : null;
    }

    private static ShopifyCheckout? ToCheckout(CheckoutNode? node)
    {
        if (node is null || NumericId(node.Id) is not { } id)
            return null;

        var customer = node.Customer;
        return new ShopifyCheckout(
            id,
            Blank(node.Name),
            node.CreatedAt.UtcDateTime,
            node.CompletedAt?.UtcDateTime,
            NumericId(customer?.Id),
            Blank($"{customer?.FirstName} {customer?.LastName}") ?? Blank(node.ShippingAddress?.Name) ?? Blank(node.BillingAddress?.Name),
            Blank(customer?.DefaultEmailAddress?.EmailAddress),
            Blank(customer?.DefaultPhoneNumber?.PhoneNumber) ?? Blank(node.ShippingAddress?.Phone) ?? Blank(node.BillingAddress?.Phone),
            decimal.TryParse(node.TotalPriceSet?.ShopMoney?.Amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var total) ? total : 0m,
            Blank(node.TotalPriceSet?.ShopMoney?.CurrencyCode),
            Blank(node.AbandonedCheckoutUrl));
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record CheckoutsData(CheckoutConnection? AbandonedCheckouts);
    private sealed record CheckoutConnection(List<CheckoutNode?>? Nodes, PageInfoNode? PageInfo);
    private sealed record PageInfoNode(bool HasNextPage, string? EndCursor);
    private sealed record CheckoutNode(
        string Id, string? Name, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt, string? AbandonedCheckoutUrl,
        MoneyBagNode? TotalPriceSet, CustomerNode? Customer, AddressNode? ShippingAddress, AddressNode? BillingAddress);
    private sealed record MoneyBagNode(MoneyNode? ShopMoney);
    private sealed record MoneyNode(string? Amount, string? CurrencyCode);
    private sealed record CustomerNode(string? Id, string? FirstName, string? LastName, EmailNode? DefaultEmailAddress, PhoneNode? DefaultPhoneNumber);
    private sealed record EmailNode(string? EmailAddress);
    private sealed record PhoneNode(string? PhoneNumber, string? MarketingState);
    private sealed record AddressNode(string? Name, string? Phone);

    private sealed record OrdersData(OrderConnection? Orders);
    private sealed record OrderConnection(List<OrderNode>? Nodes);
    private sealed record OrderNode(string Id, DateTimeOffset? CancelledAt);

    private sealed record CustomerData(ConsentCustomerNode? Customer);
    private sealed record ConsentCustomerNode(string? Id, PhoneNode? DefaultPhoneNumber);

    private sealed record ShopData(ShopNode? Shop);
    private sealed record ShopNode(DomainNode? PrimaryDomain);
    private sealed record DomainNode(string? Url);
}
