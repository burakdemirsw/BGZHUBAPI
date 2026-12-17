#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed class IkasCheckoutService(
    IIkasService ikasService,
    IMarketplaceCredentialProvider credentialProvider,
    ILogger<IkasCheckoutService> logger) : IIkasCheckoutService
{
    private const string ProviderCode = "ikas";
    private const string StoreHost = ".myikas.com";

    /// <summary>ikas'ın sayfa üst sınırı.</summary>
    private const int PageSize = 200;

    /// <summary>Bir okumada en çok 5.000 kayıt; site "sonraki sayfa var" demeyi bırakmazsa sonsuz döngü olmasın.</summary>
    private const int MaxPages = 25;

    private const string CompletedStatus = "COMPLETED";
    private const string ClosedStatus = "KILLED";
    private const string RecoveredStatus = "RECOVERED";
    private const string SubscribedStatus = "SUBSCRIBED";

    /// <summary>Müşterinin verdiği sipariş sayılmayan durumlar.</summary>
    private static readonly HashSet<string> InvalidOrderStatuses = ["DRAFT", "CANCELLED"];
    private const string FailedPaymentStatus = "FAILED";

    /// <inheritdoc />
    public async Task<IReadOnlyList<IkasCheckout>> GetAbandonedCheckoutsAsync(
        Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default)
    {
        var lastActivityDate = new { gte = ToMilliseconds(startUtc), lte = ToMilliseconds(endUtc) };
        var checkouts = new Dictionary<string, IkasCheckout>(StringComparer.Ordinal);
        for (var page = 1; page <= MaxPages; page++)
        {
            var data = await ikasService.QueryAsync<CheckoutsData>(
                companyId, IkasCheckoutQueries.AbandonedCheckouts,
                new { lastActivityDate, pagination = new { page, limit = PageSize } }, cancellationToken);

            foreach (var node in data.ListAbandonedCheckouts?.Data ?? [])
                checkouts.TryAdd(node.Id, ToCheckout(node, storeUrl: null));

            if (data.ListAbandonedCheckouts?.HasNext != true)
                break;
        }

        return checkouts.Values
            .Where(c => c is { IsCompleted: false, IsClosed: false })
            .OrderByDescending(c => c.LastActivityDate)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IkasCheckout?> GetCheckoutAsync(Guid companyId, string checkoutId, CancellationToken cancellationToken = default)
    {
        // ikas kimlikleri UUID'dir; başka bir değer (ör. elle yazılan numara) sorguda hata verir.
        if (!Guid.TryParse(checkoutId, out _))
            return null;

        var data = await ikasService.QueryAsync<CheckoutsData>(
            companyId, IkasCheckoutQueries.CheckoutById, new { id = checkoutId }, cancellationToken);
        var node = data.ListAbandonedCheckouts?.Data?.FirstOrDefault(c => c.Id == checkoutId);
        if (node is null)
            return null;

        var storeUrl = ToUrl(node.Cart?.StorefrontRouting?.Domain) ?? await GetStoreUrlAsync(companyId, cancellationToken);
        return ToCheckout(node, storeUrl);
    }

    /// <inheritdoc />
    public async Task<bool> HasOrderAfterAsync(
        Guid companyId, string? customerId, string? email, DateTime afterUtc, CancellationToken cancellationToken = default)
    {
        var (query, value) = customerId is not null
            ? (IkasCheckoutQueries.OrdersByCustomerId, customerId)
            : (IkasCheckoutQueries.OrdersByCustomerEmail, email);
        if (value is null)
            return false;

        var data = await ikasService.QueryAsync<OrdersData>(companyId, query, new { value, after = ToMilliseconds(afterUtc) }, cancellationToken);
        return (data.ListOrder?.Data ?? [])
            .Any(o => !InvalidOrderStatuses.Contains(o.Status ?? string.Empty) && o.OrderPaymentStatus != FailedPaymentStatus);
    }

    /// <inheritdoc />
    public async Task<bool> HasSmsConsentAsync(Guid companyId, string customerId, CancellationToken cancellationToken = default)
    {
        var data = await ikasService.QueryAsync<CustomersData>(
            companyId, IkasCheckoutQueries.CustomerSmsConsent, new { id = customerId }, cancellationToken);
        return (data.ListCustomer?.Data ?? []).Any(c => c.Id == customerId && c.SmsSubscriptionStatus == SubscribedStatus);
    }

    /// <inheritdoc />
    public async Task<string?> GetStoreUrlAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await ikasService.QueryAsync<StorefrontsData>(companyId, IkasCheckoutQueries.StoreDomains, new { }, cancellationToken);
            var domain = (data.ListStorefront ?? [])
                .Where(s => s.Deleted != true)
                .SelectMany(s => s.Domains ?? [])
                .Where(d => d.Deleted != true)
                .OrderByDescending(d => d.IsDefault == true)
                .FirstOrDefault();
            if (ToUrl(domain?.Name) is { } url)
                return url;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "İkas mağazasının alan adı okunamadı, myikas.com adresi kullanılacak. CompanyId={CompanyId}", companyId);
        }

        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var storeName = Blank(credentials.Get("store_name"));
        return storeName is null || storeName.Contains('.') ? ToUrl(storeName) : ToUrl(storeName + StoreHost);
    }

    private static IkasCheckout ToCheckout(CheckoutNode node, string? storeUrl)
    {
        var customer = node.Customer;
        return new IkasCheckout(
            node.Id,
            FromMilliseconds(node.Cart?.LastActivityDate ?? node.UpdatedAt ?? node.CreatedAt),
            node.Status == CompletedStatus || node.RecoveryStatus == RecoveredStatus || node.OrderId is not null || node.OrderedAt is not null,
            node.Status == ClosedStatus,
            Blank(customer?.Id),
            FullName(customer?.FirstName, customer?.LastName)
                ?? FullName(node.ShippingAddress?.FirstName, node.ShippingAddress?.LastName)
                ?? FullName(node.BillingAddress?.FirstName, node.BillingAddress?.LastName),
            Blank(customer?.Email),
            Blank(customer?.Phone) ?? Blank(node.ShippingAddress?.Phone) ?? Blank(node.BillingAddress?.Phone),
            Math.Round(node.TotalFinalPrice ?? 0, 2, MidpointRounding.AwayFromZero),
            Blank(node.Cart?.CurrencyCode),
            BuildCheckoutUrl(node, storeUrl));
    }

    /// <summary>
    /// ikas devam adresini vermez; biçimi ikas'ın mağaza kütüphanesindekiyle aynıdır (<c>@ikas/storefront</c>, <c>checkoutUrl</c>).
    /// </summary>
    private static string? BuildCheckoutUrl(CheckoutNode node, string? storeUrl)
    {
        if (storeUrl is null)
            return null;

        var path = Blank(node.Cart?.StorefrontRouting?.Path?.Trim().Trim('/'));
        return $"{storeUrl}{(path is null ? string.Empty : "/" + path)}/checkout?id={Uri.EscapeDataString(node.Id)}&step=info";
    }

    private static string? ToUrl(string? domain)
    {
        var value = Blank(domain)?.TrimEnd('/');
        if (value is null)
            return null;

        return value.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? value : $"https://{value}";
    }

    private static string? FullName(string? firstName, string? lastName) => Blank($"{firstName} {lastName}");

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static long ToMilliseconds(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();

    private static DateTime FromMilliseconds(long? milliseconds)
        => milliseconds is { } value ? DateTimeOffset.FromUnixTimeMilliseconds(value).UtcDateTime : DateTime.UtcNow;

    private sealed record CheckoutsData(CheckoutPage? ListAbandonedCheckouts);
    private sealed record CheckoutPage(bool HasNext, List<CheckoutNode>? Data);
    private sealed record CheckoutNode(
        string Id, string? Status, string? RecoveryStatus, string? OrderId, long? OrderedAt, decimal? TotalFinalPrice, long? CreatedAt,
        long? UpdatedAt, CustomerNode? Customer, AddressNode? ShippingAddress, AddressNode? BillingAddress, CartNode? Cart);
    private sealed record CustomerNode(string? Id, string? FirstName, string? LastName, string? Email, string? Phone);
    private sealed record AddressNode(string? FirstName, string? LastName, string? Phone);
    private sealed record CartNode(string? CurrencyCode, long? LastActivityDate, RoutingNode? StorefrontRouting);
    private sealed record RoutingNode(string? Domain, string? Path);

    private sealed record OrdersData(OrderPage? ListOrder);
    private sealed record OrderPage(List<OrderNode>? Data);
    private sealed record OrderNode(string Id, string? Status, string? OrderPaymentStatus);

    private sealed record CustomersData(CustomerPage? ListCustomer);
    private sealed record CustomerPage(List<ConsentNode>? Data);
    private sealed record ConsentNode(string Id, string? SmsSubscriptionStatus);

    private sealed record StorefrontsData(List<StorefrontNode>? ListStorefront);
    private sealed record StorefrontNode(bool? Deleted, List<DomainNode>? Domains);
    private sealed record DomainNode(string? Name, bool? IsDefault, bool? Deleted);
}
