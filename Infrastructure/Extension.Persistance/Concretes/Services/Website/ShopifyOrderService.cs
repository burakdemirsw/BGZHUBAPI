using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed class ShopifyOrderService(IShopifyService shopifyService, ILogger<ShopifyOrderService> logger) : IShopifyOrderService
{
    private const string WriteOrdersScope = "write_orders";
    private const string DeliveredStatus = "DELIVERED";
    private const string PendingStatus = "PENDING";
    private const string OrderGidPrefix = "gid://shopify/Order/";
    private const string VariantGidPrefix = "gid://shopify/ProductVariant/";
    private const string CustomerGidPrefix = "gid://shopify/Customer/";
    /// <summary>Shopify'ın sipariş etiketi sınırı.</summary>
    private const int MaxTagLength = 40;
    private const int MaxListPageSize = 25;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    /// <summary>Shopify'ın çalıştırmadan reddettiği istek (izin, istek sınırı): "Shopify API hata: 403 - …".</summary>
    private static readonly Regex ClientErrorStatus = new(@"Shopify API hata: 4\d\d\b", RegexOptions.CultureInvariant);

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

    /// <inheritdoc />
    public async Task<bool?> SupportsOrderCreateAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await RunAsync<TypeData>(companyId, ShopifyOrderWriteQueries.OrderCreateInputType, new { }, allowMutation: false, cancellationToken);
            return data.Type is not null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Shopify API sürümünde sipariş açma olup olmadığı okunamadı. CompanyId={CompanyId}", companyId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<string?> FindCustomerIdAsync(Guid companyId, string phone, string? email, CancellationToken cancellationToken = default)
    {
        var digits = Digits(phone);
        if (digits.Length == 0)
            return null;

        var mail = Blank(email);
        var query = $"phone:\"{Escape(phone)}\"" + (mail is null ? string.Empty : $" OR email:\"{Escape(mail)}\"");
        var data = await RunAsync<CustomersData>(
            companyId, ShopifyOrderWriteQueries.CustomersByContact, new { query }, allowMutation: false, cancellationToken);

        // Arama benzer kayıtları da getirebilir: önce telefonu, sonra e-postası birebir tutan müşteri alınır.
        var customers = data.Customers?.Nodes ?? [];
        return (customers.FirstOrDefault(c => Digits(c.DefaultPhoneNumber?.PhoneNumber) == digits)
            ?? customers.FirstOrDefault(c => mail is not null
                && string.Equals(Blank(c.DefaultEmailAddress?.EmailAddress), mail, StringComparison.OrdinalIgnoreCase)))?.Id;
    }

    /// <inheritdoc />
    public async Task<ShopifyCreatedOrder> CreateOrderAsync(Guid companyId, ShopifyOrderCreateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var payload = await SendCreateAsync(companyId, request, withOptionalParts: true, cancellationToken);
        // Shopify müşteriyi (izin, aynı telefonlu başka müşteri) ya da ödeme satırını kabul etmediyse sipariş açılmamıştır: onlarsız bir
        // kez daha gönderilir. Müşterinin adı, telefonu ve ödeme yöntemi siparişin adresinde ve notunda yine yazar.
        if (payload.Order is null && (payload.UserErrors ?? []).Any(IsOptionalPartError))
        {
            logger.LogWarning("Shopify siparişin müşterisini ya da ödeme satırını kabul etmedi, onlarsız açılıyor. CompanyId={CompanyId}, Error={Error}",
                companyId, JoinErrors(payload.UserErrors));
            payload = await SendCreateAsync(companyId, request, withOptionalParts: false, cancellationToken);
        }

        if (payload.Order is not { } order)
            throw new ShopifyRequestRejectedException(JoinErrors(payload.UserErrors) ?? "Shopify siparişi açmadı.");

        return new ShopifyCreatedOrder(
            order.Id,
            CleanNumber(order.Name),
            Blank(order.Customer?.Id),
            decimal.TryParse(order.CurrentTotalPriceSet?.ShopMoney?.Amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var total) ? total : null,
            Blank(order.DisplayFinancialStatus));
    }

    /// <inheritdoc />
    public async Task<ShopifyOrderPaymentState?> GetOrderPaymentStateAsync(Guid companyId, string orderId, CancellationToken cancellationToken = default)
    {
        if (ToGid(OrderGidPrefix, orderId) is not { } id)
            return null;

        var data = await RunAsync<OrderStateData>(companyId, ShopifyOrderWriteQueries.OrderPaymentState, new { id }, allowMutation: false, cancellationToken);
        return data.Order is { } order
            ? new ShopifyOrderPaymentState(Blank(order.DisplayFinancialStatus), Blank(order.DisplayFulfillmentStatus), order.CancelledAt)
            : null;
    }

    private async Task<CreatePayload> SendCreateAsync(
        Guid companyId, ShopifyOrderCreateRequest request, bool withOptionalParts, CancellationToken cancellationToken)
    {
        var address = ToAddressInput(request.Address);
        var variables = new
        {
            order = new
            {
                currency = request.CurrencyCode,
                email = Blank(request.Customer.Email),
                phone = request.Customer.Phone,
                financialStatus = PendingStatus,
                taxesIncluded = true,
                customer = withOptionalParts ? ToCustomerInput(request) : null,
                lineItems = request.Lines.Select(l => new
                {
                    variantId = ToGid(VariantGidPrefix, l.VariantId) ?? throw new ShopifyRequestRejectedException($"Ürünün Shopify numarası geçersiz: {l.VariantId}"),
                    quantity = l.Quantity,
                    priceSet = Money(l.UnitPrice, request.CurrencyCode),
                    requiresShipping = true,
                }),
                shippingLines = request.ShippingLines.Select(s => new { title = s.Title, priceSet = Money(s.Amount, request.CurrencyCode) }),
                shippingAddress = address,
                billingAddress = address,
                discountCode = request.Discount is { } discount
                    ? new { itemFixedDiscountCode = new { code = discount.Title, amountSet = Money(discount.Amount, request.CurrencyCode) } }
                    : null,
                // Para alınmadı: bekleyen ödeme satırı, siparişte ödeme yönteminin adını gösterir.
                transactions = withOptionalParts
                    ? new[] { new { kind = "SALE", status = PendingStatus, gateway = request.PaymentName, amountSet = Money(request.GrandTotal, request.CurrencyCode) } }
                    : null,
                note = Blank(request.Note),
                tags = request.Tags.Select(Blank).OfType<string>().Select(t => t.Length > MaxTagLength ? t[..MaxTagLength] : t).ToList(),
            },
            options = new { inventoryBehaviour = "DECREMENT_OBEYING_POLICY", sendReceipt = false, sendFulfillmentReceipt = false },
        };

        try
        {
            return (await shopifyService.RunAsync<CreateData>(companyId, ShopifyOrderWriteQueries.CreateOrder, variables, allowMutation: true, cancellationToken))
                .OrderCreate ?? throw new InvalidOperationException("Shopify sipariş açma sonuç dönmedi.");
        }
        catch (AppException ex) when (IsRejectedBeforeRun(ex.Message))
        {
            // İstek Shopify'da çalışmadan reddedildi (girdi hatası, izin): sipariş açılmamıştır.
            throw new ShopifyRequestRejectedException(ex.Message);
        }
    }

    private static object ToCustomerInput(ShopifyOrderCreateRequest request)
        => ToGid(CustomerGidPrefix, request.CustomerId) is { } id
            ? new { toAssociate = new { id } }
            : new
            {
                toUpsert = new
                {
                    firstName = request.Customer.FirstName,
                    lastName = request.Customer.LastName,
                    phone = request.Customer.Phone,
                    email = Blank(request.Customer.Email),
                },
            };

    private static object ToAddressInput(ShopifyOrderCreateAddress address) => new
    {
        firstName = address.FirstName,
        lastName = address.LastName,
        phone = address.Phone,
        address1 = address.AddressLine,
        city = address.City,
        provinceCode = Blank(address.ProvinceCode),
        countryCode = address.CountryCode,
        zip = Blank(address.PostalCode),
    };

    private static object Money(decimal amount, string currencyCode)
        => new { shopMoney = new { amount = amount.ToString("0.00", CultureInfo.InvariantCulture), currencyCode } };

    /// <summary>Müşteri ya da ödeme satırından kaynaklanan red; onlarsız yeniden denenebilir.</summary>
    private static bool IsOptionalPartError(CreateUserError error)
        => (error.Field ?? []).Any(f => f is "customer" or "transactions");

    /// <summary>
    /// Shopify'ın çalıştırmadan döndürdüğü hata: GraphQL girdi hatası ya da 4xx (izin, istek sınırı). Shopify'ın iç hatası ve 5xx
    /// belirsizdir, sipariş açılmış olabilir.
    /// </summary>
    private static bool IsRejectedBeforeRun(string message)
        => !message.Contains("Internal error", StringComparison.OrdinalIgnoreCase)
            && (message.Contains("GraphQL hatası", StringComparison.Ordinal) || ClientErrorStatus.IsMatch(message));

    private static string? JoinErrors(List<CreateUserError>? errors)
        => errors is { Count: > 0 } ? string.Join(" ", errors.Select(e => e.Message).OfType<string>()) : null;

    /// <summary>Numara ("123") ya da kimlik ("gid://shopify/Order/123") → kimlik; geçersizse null.</summary>
    private static string? ToGid(string prefix, string? value)
    {
        var text = Blank(value);
        if (text is null)
            return null;
        if (text.StartsWith(prefix, StringComparison.Ordinal))
            return text;
        return text.All(char.IsAsciiDigit) ? prefix + text : null;
    }

    private static string Digits(string? value) => new((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

    private static string Escape(string value)
        => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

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

    private sealed record TypeData([property: JsonPropertyName("__type")] TypeNode? Type);
    private sealed record TypeNode(string? Name);

    private sealed record CustomersData(NodeList<CustomerNode>? Customers);
    private sealed record CustomerNode(string Id, PhoneNode? DefaultPhoneNumber, EmailNode? DefaultEmailAddress);
    private sealed record PhoneNode(string? PhoneNumber);
    private sealed record EmailNode(string? EmailAddress);

    private sealed record CreateData(CreatePayload? OrderCreate);
    private sealed record CreatePayload(CreatedOrderNode? Order, List<CreateUserError>? UserErrors);
    private sealed record CreatedOrderNode(string Id, string? Name, string? DisplayFinancialStatus, CustomerIdNode? Customer, MoneyBagNode? CurrentTotalPriceSet);
    private sealed record CustomerIdNode(string? Id);
    private sealed record CreateUserError(List<string>? Field, string? Message);

    private sealed record OrderStateData(OrderStateNode? Order);
    private sealed record OrderStateNode(string Id, DateTimeOffset? CancelledAt, string? DisplayFinancialStatus, string? DisplayFulfillmentStatus);
}
