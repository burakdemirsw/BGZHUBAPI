using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Domain.Entities;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// İkas'ta sipariş açma ve iptal etme (site sohbeti). Açma isteği müşterinin adını, telefonunu ve adresini taşıdığı için gövdesi istek loguna
/// yazılmaz; çağıran kişisel veri içermeyen kendi kaydını tutar.
/// </summary>
public partial class IkasService
{
    private const string WriteOrdersScope = "WRITE_ORDERS";
    private const string TurkeyIso2 = "TR";

    /// <summary>ikas'ın isteği çalıştırmadan döndürdüğü hata kodları.</summary>
    private static readonly HashSet<string> RejectedErrorCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "GRAPHQL_PARSE_FAILED",
        "GRAPHQL_VALIDATION_FAILED",
        "BAD_USER_INPUT",
        "UNAUTHENTICATED",
        "FORBIDDEN",
        "LOGIN_REQUIRED",
    };

    /// <inheritdoc />
    public Task<IkasOrderSetup> GetOrderSetupAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_get_order_setup", async () =>
        {
            var store = await ReadOrderStoreAsync(companyId, cancellationToken);
            return new IkasOrderSetup(HasWriteOrdersScope(store.Me?.Scopes), ToSalesChannels(store), ToPaymentGateways(store));
        });

    /// <inheritdoc />
    public Task<IReadOnlyList<IkasSalesChannel>> GetSalesChannelsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_get_sales_channels",
            async () => ToSalesChannels(await ReadOrderStoreAsync(companyId, cancellationToken)));

    private async Task<IkasOrderStoreData> ReadOrderStoreAsync(Guid companyId, CancellationToken cancellationToken)
        => (await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasOrderStoreData>>(
            companyId, IkasGraphQlQueries.OrderSetupQuery, cancellationToken: cancellationToken))?.Data
            ?? throw new InvalidOperationException("İkas mağaza bilgileri okunamadı.");

    private static IReadOnlyList<IkasSalesChannel> ToSalesChannels(IkasOrderStoreData store)
        => (store.ListSalesChannel ?? [])
            .Where(c => c.Deleted != true)
            .Select(c => new IkasSalesChannel(
                c.Id, NormalizeOptional(c.Name) ?? c.Id, c.Type, (c.PaymentGateways ?? []).Select(g => g.Id).ToList()))
            .ToList();

    /// <summary>Mağazanın kullanılabilir ödeme yöntemleri; türü tanınmayan yöntem atlanır.</summary>
    private static List<IkasPaymentGateway> ToPaymentGateways(IkasOrderStoreData store)
        => (store.ListPaymentGateway ?? [])
            .Where(g => g.Deleted != true && g.IsPassive != true)
            .SelectMany<IkasOrderGatewayItem, IkasPaymentGateway>(g => Enum.TryParse<PaymentMethodTypeEnum>(g.PaymentMethodType, out var type)
                ? [new IkasPaymentGateway(g.Id, NormalizeOptional(g.Name), type)]
                : [])
            .ToList();

    /// <inheritdoc />
    public Task<IkasAddressRegion?> FindAddressRegionAsync(Guid companyId, string cityName, string districtName, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_get_address_region", async () =>
        {
            var countries = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasCountryData>>(
                companyId, IkasGraphQlQueries.ListCountryQuery, new { iso2 = new { eq = TurkeyIso2 } }, cancellationToken);
            if (countries?.Data?.ListCountry?.FirstOrDefault() is not { } country)
                return null;

            var states = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasStateData>>(
                companyId, IkasGraphQlQueries.ListStateQuery, new { countryId = new { eq = country.Id } }, cancellationToken);
            var stateList = states?.Data?.ListState ?? [];
            if (stateList.Count == 0)
                return new IkasAddressRegion(country, null, null, null);

            var cities = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasCityData>>(
                companyId, IkasGraphQlQueries.ListCityQuery, new { stateId = ToInFilter(stateList.Select(s => s.Id!).ToList()) }, cancellationToken);
            if (FindPlace(cities?.Data?.ListCity, cityName) is not { } city)
                return new IkasAddressRegion(country, null, null, null);

            var districts = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasDistrictData>>(
                companyId, IkasGraphQlQueries.ListDistrictQuery, new { cityId = new { eq = city.Id } }, cancellationToken);
            var district = FindPlace(districts?.Data?.ListDistrict, districtName);

            return new IkasAddressRegion(
                country,
                stateList.FirstOrDefault(s => s.Id == city.StateId),
                new IkasOrderAddressRef { Id = city.Id, Name = city.Name },
                district is null ? null : new IkasOrderAddressRef { Id = district.Id, Name = district.Name });
        });

    /// <inheritdoc />
    public Task<IkasCreatedOrder> CreateOrderAsync(Guid companyId, IkasCreateOrderRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Okuma tipi verilir: istek logu (ExtensionRequestLogs) gövdeyi olduğu gibi yazar, kişisel veri oraya girmemelidir.
        return ExecuteWithLogContextAsync(companyId, "ikas_create_order", async () =>
        {
            IkasGraphQlResponse<IkasCreateOrderData>? response;
            try
            {
                response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasCreateOrderData>>(
                    companyId, IkasGraphQlQueries.CreateOrderMutation, new { input = ToCreateOrderInput(request) }, cancellationToken);
            }
            catch (IkasApiException ex) when (IsRejected(ex))
            {
                throw new IkasRequestRejectedException(ex.Message, ex);
            }

            // Ne hata ne sipariş: açılıp açılmadığı bilinmiyor.
            var order = response?.Data?.CreateOrderWithTransactions
                ?? throw new InvalidOperationException("İkas sipariş kaydı sonuç dönmedi.");
            return new IkasCreatedOrder(
                order.Id,
                NormalizeOptional(order.OrderNumber),
                NormalizeOptional(order.Customer?.Id) ?? NormalizeOptional(order.CustomerId),
                order.TotalFinalPrice,
                Enum.TryParse<OrderPaymentStatusEnum>(order.OrderPaymentStatus, out var status) ? status : null);
        }, ExtensionToolTypes.Read);
    }

    /// <inheritdoc />
    public Task CancelOrderLinesAsync(
        Guid companyId, string orderId, IReadOnlyList<IkasCancelOrderLine> lines, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderId);
        ArgumentNullException.ThrowIfNull(lines);

        var input = new
        {
            orderId,
            orderLineItems = lines
                .Select(l => new { orderLineItemId = l.LineId, quantity = l.Quantity, price = l.UnitPrice, restockItems = true })
                .ToList(),
        };
        return ExecuteWithLogContextAsync(companyId, "ikas_cancel_order", async () =>
        {
            IkasGraphQlResponse<IkasCancelOrderData>? response;
            try
            {
                response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasCancelOrderData>>(
                    companyId, IkasGraphQlQueries.CancelOrderLineMutation, new { input }, cancellationToken);
            }
            catch (IkasApiException ex) when (IsRejected(ex))
            {
                throw new IkasRequestRejectedException(ex.Message, ex);
            }

            // Ne hata ne sipariş: iptalin yapılıp yapılmadığı bilinmiyor.
            return response?.Data?.CancelOrderLine ?? throw new InvalidOperationException("İkas sipariş iptali sonuç dönmedi.");
        }, ExtensionToolTypes.Write);
    }

    private static Dictionary<string, object?> ToCreateOrderInput(IkasCreateOrderRequest request)
    {
        var customer = string.IsNullOrWhiteSpace(request.CustomerId)
            ? WithoutNulls(new()
            {
                ["email"] = NormalizeOptional(request.CustomerEmail),
                ["firstName"] = request.CustomerFirstName,
                ["lastName"] = request.CustomerLastName,
            })
            : new() { ["id"] = request.CustomerId };
        var address = ToAddressInput(request.Address);

        var order = new Dictionary<string, object?>
        {
            ["salesChannelId"] = request.SalesChannelId,
            ["currencyCode"] = request.CurrencyCode,
            ["customer"] = customer,
            ["shippingAddress"] = address,
            ["billingAddress"] = address,
            ["shippingMethod"] = nameof(OrderShippingMethodEnum.SHIPMENT),
            ["shippingLines"] = request.ShippingLines.Select(l => new { title = l.Title, price = l.Amount }).ToList(),
            ["orderLineItems"] = request.Lines
                .Select(l => new { variant = new { id = l.VariantId }, quantity = l.Quantity, price = l.UnitPrice })
                .ToList(),
            ["orderAdjustments"] = request.Discount is { } discount
                ? new[] { new { name = discount.Title, amount = discount.Amount, amountType = "AMOUNT", type = "DECREMENT", order = 1 } }
                : null,
            ["note"] = NormalizeOptional(request.Note),
        };

        return new Dictionary<string, object?>
        {
            ["order"] = WithoutNulls(order),
            ["transactions"] = new[] { new { paymentGatewayId = request.PaymentGatewayId, amount = request.PaidAmount } },
        };
    }

    private static Dictionary<string, object?> ToAddressInput(IkasCreateOrderAddress address)
    {
        var region = address.Region;
        return WithoutNulls(new()
        {
            ["firstName"] = address.FirstName,
            ["lastName"] = address.LastName,
            ["phone"] = NormalizeOptional(address.Phone),
            ["addressLine1"] = address.AddressLine,
            ["postalCode"] = NormalizeOptional(address.PostalCode),
            ["country"] = WithoutNulls(new()
            {
                ["id"] = region.Country.Id,
                ["name"] = region.Country.Name,
                ["iso2"] = region.Country.Iso2,
                ["iso3"] = region.Country.Iso3,
            }),
            ["state"] = ToPlaceInput(region.State, name: null),
            ["city"] = ToPlaceInput(region.City, address.CityName),
            ["district"] = ToPlaceInput(region.District, address.DistrictName),
            ["isDefault"] = false,
        });
    }

    private static Dictionary<string, object?>? ToPlaceInput(IkasOrderAddressRef? place, string? name)
        => (place?.Name ?? name) is { } placeName
            ? WithoutNulls(new() { ["id"] = place?.Id, ["name"] = placeName })
            : null;

    /// <summary>Boş alan hiç gönderilmez: ikas null gönderilen alanı reddedebilir ya da var olanı silebilir.</summary>
    private static Dictionary<string, object?> WithoutNulls(Dictionary<string, object?> input)
        => input.Where(field => field.Value is not null).ToDictionary(field => field.Key, field => field.Value);

    private static bool IsRejected(IkasApiException ex)
        => ex.StatusCode is 400 or 401 or 403 or 422 or 429 || (ex.ErrorCode is { } code && RejectedErrorCodes.Contains(code));

    private static bool? HasWriteOrdersScope(List<string>? scopes)
        => scopes is { Count: > 0 } ? scopes.Any(s => string.Equals(s, WriteOrdersScope, StringComparison.OrdinalIgnoreCase)) : null;

    /// <summary>Yer adı büyük / küçük harf ve Türkçe harf ayrımı olmadan karşılaştırılır ("İSTANBUL", "Istanbul").</summary>
    private static IkasPlaceItem? FindPlace(List<IkasPlaceItem>? places, string name)
    {
        var key = ToPlaceKey(name);
        return places?.FirstOrDefault(p => ToPlaceKey(p.Name) == key);
    }

    private static string ToPlaceKey(string? value)
        => new((value ?? string.Empty)
            .Normalize(NormalizationForm.FormD)
            .ToLowerInvariant()
            .Where(char.IsLetterOrDigit)
            .Select(c => c == 'ı' ? 'i' : c)
            .ToArray());

    private sealed record IkasOrderStoreData(IkasMe? Me, List<IkasOrderChannelItem>? ListSalesChannel, List<IkasOrderGatewayItem>? ListPaymentGateway);
    private sealed record IkasMe(List<string>? Scopes);
    private sealed record IkasOrderChannelItem(string Id, string? Name, string? Type, bool? Deleted, List<IkasIdRef>? PaymentGateways);
    /// <summary>PaymentMethodType metin okunur: ikas'ın eklediği yeni bir tür bütün yanıtı okunamaz yapmasın.</summary>
    private sealed record IkasOrderGatewayItem(string Id, string? Name, string? PaymentMethodType, bool? Deleted, bool? IsPassive);

    private sealed record IkasCountryData(List<IkasOrderAddressRef>? ListCountry);
    private sealed record IkasStateData(List<IkasOrderAddressRef>? ListState);
    private sealed record IkasCityData(List<IkasPlaceItem>? ListCity);
    private sealed record IkasDistrictData(List<IkasPlaceItem>? ListDistrict);
    private sealed record IkasPlaceItem(string Id, string Name, string? StateId);

    private sealed record IkasCancelOrderData(IkasIdRef? CancelOrderLine);

    private sealed record IkasCreateOrderData(IkasCreatedOrderItem? CreateOrderWithTransactions);
    /// <summary>Durum metin olarak okunur: ikas yeni bir durum eklerse açılmış siparişin sonucu kaybolmasın.</summary>
    private sealed record IkasCreatedOrderItem(
        string Id, string? OrderNumber, string? OrderPaymentStatus, decimal? TotalFinalPrice, string? CustomerId, IkasIdRef? Customer);
}
