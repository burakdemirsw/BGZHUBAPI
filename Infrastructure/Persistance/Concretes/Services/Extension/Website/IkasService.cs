using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

public class IkasService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    ILogger<IkasService> logger) : IIkasService
{
    private const string ProviderCode = "ikas";
    private const string DefaultApiVersion = "v1";
    private static readonly TimeSpan AccessTokenRefreshSkew = TimeSpan.FromSeconds(30);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SemaphoreSlim _accessTokenLock = new(1, 1);
    private string _cachedAccessToken = string.Empty;
    private DateTime _cachedAccessTokenExpiresAtUtc = DateTime.MinValue;

    private const string AddressFieldsFragment = """
        id
        addressLine1
        addressLine2
        city { id code name }
        company
        country { id code iso2 iso3 name }
        district { id code name }
        firstName
        identityNumber
        isDefault
        lastName
        phone
        postalCode
        region { id name }
        state { id code name }
        taxNumber
        taxOffice
    """;

    /// <summary>
    /// İkas üzerinde order number ile tekil siparişi getirir.
    /// </summary>
    public async Task<List<IkasOrder>> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);

        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, "ikas_get_order");
            isLocalContext = true;
        }

        try
        {
            var query = SanitizeQuery(new IkasOrderQuery(OrderNumber: orderNumber.Trim(), Page: 1, Limit: 1));
            var graphQlQuery = BuildGraphQlQuery(query);

            var responseData = await RunGraphQlQueryAsync<IkasOrderResponse>(companyId, graphQlQuery, cancellationToken);
            var orders = responseData?.Data?.ListOrder?.Data;

            return orders is { Count: > 0 } ? [orders[0]] : [];
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "İkas tekil sipariş getirme başarısız. CompanyId={CompanyId}, OrderNumber={OrderNumber}", companyId, orderNumber);
            throw;
        }
        finally
        {
            if (isLocalContext)
            {
                contextAccessor.Clear();
            }
        }
    }

    /// <summary>
    /// Merkezi GraphQL çalıştırma metodu.
    /// </summary>
    private async Task<T?> RunGraphQlQueryAsync<T>(Guid companyId, string graphQlQuery, CancellationToken cancellationToken)
    {
        var settings = await ResolveConnectionSettingsAsync(companyId, cancellationToken);
        var accessToken = await GetAccessTokenAsync(settings.StoreName, settings.ApiKey, settings.ApiSecret, cancellationToken);

        using var client = CreateGraphQlClient(settings.ApiVersion, accessToken);
        using var request = CreateGraphQlRequest(graphQlQuery);

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"İkas API hata: {(int)response.StatusCode} - {content}");

        if (HasGraphQlErrors(content, out var graphQlError))
            throw new InvalidOperationException(graphQlError);

        if (string.IsNullOrWhiteSpace(content))
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(content, JsonOptions);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "GraphQL yanıtı deserialized edilemedi. Yanıt: {Content}", content);
            return default;
        }
    }

    private async Task<IkasConnectionSettings> ResolveConnectionSettingsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);

        return new IkasConnectionSettings(
            credentials.Require("store_name"),
            credentials.Require("api_key"),
            credentials.Require("api_secret"),
            credentials.Get("api_version") ?? DefaultApiVersion);
    }

    private async Task<string> GetAccessTokenAsync(string storeName, string apiKey, string apiSecret, CancellationToken cancellationToken)
    {
        if (IsTokenValid()) return _cachedAccessToken;

        await _accessTokenLock.WaitAsync(cancellationToken);
        try
        {
            if (IsTokenValid()) return _cachedAccessToken;

            var normalizedStoreName = NormalizeStoreName(storeName);
            var tokenUrl = $"https://{normalizedStoreName}.myikas.com/api/admin/oauth/token";

            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
            {
                Content = new FormUrlEncodedContent([
                    new("grant_type", "client_credentials"),
                    new("client_id", apiKey.Trim()),
                    new("client_secret", apiSecret.Trim())
                ])
            };
            tokenRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var client = httpClientFactory.CreateClient("extension-http-logger");
            using var tokenResponse = await client.SendAsync(tokenRequest, cancellationToken);
            var tokenContent = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);

            if (!tokenResponse.IsSuccessStatusCode)
                throw new InvalidOperationException($"İkas token alınamadı. Status={(int)tokenResponse.StatusCode}, Content={tokenContent}");

            var token = JsonSerializer.Deserialize<IkasAccessTokenResponse>(tokenContent, JsonOptions);
            if (string.IsNullOrWhiteSpace(token?.AccessToken))
                throw new InvalidOperationException("İkas token response okunamadı.");

            _cachedAccessToken = token.AccessToken;
            _cachedAccessTokenExpiresAtUtc = DateTime.UtcNow + TimeSpan.FromSeconds(Math.Max(0, token.ExpiresIn)) - AccessTokenRefreshSkew;

            return _cachedAccessToken;
        }
        finally
        {
            _accessTokenLock.Release();
        }
    }

    private bool IsTokenValid() =>
        !string.IsNullOrWhiteSpace(_cachedAccessToken) && DateTime.UtcNow < _cachedAccessTokenExpiresAtUtc;

    private static HttpRequestMessage CreateGraphQlRequest(string graphQlQuery) =>
        new(HttpMethod.Post, string.Empty)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { query = graphQlQuery }), Encoding.UTF8, "application/json")
        };

    private HttpClient CreateGraphQlClient(string apiVersion, string accessToken)
    {
        var normalizedVersion = string.IsNullOrWhiteSpace(apiVersion) ? DefaultApiVersion : apiVersion.Trim().Trim('/');
        var client = httpClientFactory.CreateClient("extension-http-logger");
        client.BaseAddress = new Uri($"https://api.myikas.com/api/{normalizedVersion}/admin/graphql");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return client;
    }

    private static IkasOrderQuery SanitizeQuery(IkasOrderQuery query) =>
        query with
        {
            Page = query.Page <= 0 ? 1 : query.Page,
            Limit = Math.Clamp(query.Limit <= 0 ? 50 : query.Limit, 1, 200),
            OrderNumber = query.OrderNumber?.Trim(),
            CustomerEmail = query.CustomerEmail?.Trim()
        };

    private static string BuildGraphQlQuery(IkasOrderQuery query)
    {
        var orderNumberFilter = string.IsNullOrWhiteSpace(query.OrderNumber) ? string.Empty : $"orderNumber: {{ in: [\"{EscapeGraphQlString(query.OrderNumber)}\"] }}";
        var customerEmailFilter = string.IsNullOrWhiteSpace(query.CustomerEmail) ? string.Empty : $"customerEmail: {{ in: [\"{EscapeGraphQlString(query.CustomerEmail)}\"] }}";
        var orderedAtFilter = BuildOrderedAtFilter(query.StartDate, query.EndDate);
        var packageStatusFilter = BuildEnumInFilter("orderPackageStatus", query.OrderPackageStatuses);
        var paymentStatusFilter = BuildEnumInFilter("orderPaymentStatus", query.OrderPaymentStatuses);

        return $$"""
query {
  listOrder(
    {{orderNumberFilter}}
    {{customerEmailFilter}}
    {{orderedAtFilter}}
    {{packageStatusFilter}}
    {{paymentStatusFilter}}
    pagination: {
      page: {{query.Page}}
      limit: {{query.Limit}}
    }
    sort: "-orderedAt"
  ) {
    hasNext
    page
    limit
    count
    data {
      id
      orderNumber
      status
      cancelReason
      cancelledAt
      createdAt
      orderedAt
      dueDate
      currencyCode
      customerId
      customerOrderCount
      orderPackageStatus
      orderPaymentStatus
      totalFinalPrice
      totalPrice
      salesChannel {
        id
        name
        type
      }
      shippingMethod
      note
      isGiftPackage
      giftPackageNote
      giftPackageLines {
        isRefunded
        price
        priceListId
        taxValue
      }
      shippingLines {
        finalPrice
        isRefunded
        paymentMethod
        price
        priceListId
        shippingSettingsId
        shippingZoneRateId
        taxValue
        title
        transactionId
      }
      paymentMethods {
        paymentGatewayCode
        paymentGatewayId
        paymentGatewayName
        price
        type
      }
      billingAddress {
        {{AddressFieldsFragment}}
      }
      shippingAddress {
        {{AddressFieldsFragment}}
      }
      orderPackages {
        id
        errorMessage
        note
        orderLineItemIds
        orderPackageFulfillStatus
        orderPackageNumber
        sourceId
        stockLocationId
        trackingInfo {
          barcode
          cargoCompany
          cargoCompanyId
          isSendNotification
          trackingLink
          trackingNumber
          shippingLabelImage
        }
      }
      customer {
        id
        email
        firstName
        fullName
        isGuestCheckout
        lastName
        notificationsAccepted
        phone
        preferredLanguage
      }
      orderLineItems {
        id
        quantity
        price
        finalPrice
        status
        variant {
          id
          name
          sku
          barcodeList
        }
      }
      invoices {
        id
        appId
        appName
        hasPdf
        invoiceData
        invoiceNumber
        storeAppId
        type
      }
      orderTagIds
    }
  }
}
""";
    }

    private static string BuildEnumInFilter(string fieldName, IReadOnlyList<string>? values)
    {
        if (values is not { Count: > 0 }) return string.Empty;

        var enumValues = values
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v.Trim().ToUpperInvariant())
            .ToArray();

        return enumValues.Length == 0 ? string.Empty : $"{fieldName}: {{ in: [{string.Join(", ", enumValues)}] }}";
    }

    private static string BuildOrderedAtFilter(DateTime? startDate, DateTime? endDate)
    {
        if (!startDate.HasValue && !endDate.HasValue) return string.Empty;

        var parts = new List<string>(2);
        if (startDate.HasValue) parts.Add($"gte: {new DateTimeOffset(startDate.Value).ToUnixTimeMilliseconds()}");
        if (endDate.HasValue) parts.Add($"lte: {new DateTimeOffset(endDate.Value).ToUnixTimeMilliseconds()}");

        return $"orderedAt: {{ {string.Join(" ", parts)} }}";
    }

    private static string NormalizeStoreName(string storeName)
    {
        var trimmed = storeName.Trim();
        return trimmed.EndsWith(".myikas.com", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^11]
            : trimmed;
    }

    private static string EscapeGraphQlString(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("\"", "\\\"", StringComparison.Ordinal);

    private static bool HasGraphQlErrors(string content, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(content)) return false;

        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array &&
                errors.GetArrayLength() > 0)
            {
                var firstError = errors[0];
                if (firstError.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                {
                    error = $"İkas GraphQL hata: {msg.GetString()}";
                    return true;
                }
                error = "İkas GraphQL hata döndürdü.";
                return true;
            }
        }
        catch (JsonException) { }

        return false;
    }

    private sealed record IkasConnectionSettings(string StoreName, string ApiKey, string ApiSecret, string ApiVersion);

    private sealed record IkasAccessTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("token_type")] string TokenType,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}