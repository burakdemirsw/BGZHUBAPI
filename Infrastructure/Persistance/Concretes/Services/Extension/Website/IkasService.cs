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

/// <summary>
/// İkas için temel select (okuma) operasyonları.
/// </summary>
public class IkasService : IIkasService
{
    private const string ProviderCode = "ikas";
    private const string ToolName = "ikas_get_orders";
    private const string DefaultApiVersion = "v1";
    private static readonly TimeSpan AccessTokenRefreshSkew = TimeSpan.FromSeconds(30);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<IkasService> _logger;
    private readonly SemaphoreSlim _accessTokenLock = new(1, 1);

    private string _cachedAccessToken = string.Empty;
    private DateTime _cachedAccessTokenExpiresAtUtc = DateTime.MinValue;

    public IkasService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<IkasService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate.Value > query.EndDate.Value)
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "startDate, endDate değerinden büyük olamaz.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var storeName = credentials.Require("store_name");
            var apiKey = credentials.Require("api_key");
            var apiSecret = credentials.Require("api_secret");
            var apiVersion = credentials.Get("api_version") ?? DefaultApiVersion;
            var sanitizedQuery = SanitizeQuery(query);
            var accessToken = await GetAccessTokenAsync(storeName, apiKey, apiSecret, cancellationToken);

            using var client = CreateGraphQlClient(apiVersion, accessToken);
            var graphQlQuery = BuildGraphQlQuery(sanitizedQuery);

            using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { query = graphQlQuery }),
                    Encoding.UTF8,
                    "application/json")
            };

            using var response = await client.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"İkas API hata: {(int)response.StatusCode} - {content}");

            if (HasGraphQlErrors(content, out var graphQlError))
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, graphQlError);

            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, TryResolveOrderCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "İkas sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private async Task<string> GetAccessTokenAsync(string storeName, string apiKey, string apiSecret, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_cachedAccessToken) && DateTime.UtcNow < _cachedAccessTokenExpiresAtUtc)
            return _cachedAccessToken;

        await _accessTokenLock.WaitAsync(cancellationToken);
        try
        {
            if (!string.IsNullOrWhiteSpace(_cachedAccessToken) && DateTime.UtcNow < _cachedAccessTokenExpiresAtUtc)
                return _cachedAccessToken;

            var normalizedStoreName = NormalizeStoreName(storeName);
            var tokenUrl = $"https://{normalizedStoreName}.myikas.com/api/admin/oauth/token";

            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
            {
                Content = new FormUrlEncodedContent(
                [
                    new KeyValuePair<string, string>("grant_type", "client_credentials"),
                    new KeyValuePair<string, string>("client_id", apiKey.Trim()),
                    new KeyValuePair<string, string>("client_secret", apiSecret.Trim())
                ])
            };

            tokenRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
            using var tokenResponse = await client.SendAsync(tokenRequest, cancellationToken);
            var tokenContent = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);

            if (!tokenResponse.IsSuccessStatusCode)
                throw new InvalidOperationException($"İkas token alınamadı. Status={(int)tokenResponse.StatusCode}, Content={tokenContent}");

            var token = JsonSerializer.Deserialize<IkasAccessTokenResponse>(tokenContent, JsonOptions);
            if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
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

    private HttpClient CreateGraphQlClient(string apiVersion, string accessToken)
    {
        var normalizedVersion = string.IsNullOrWhiteSpace(apiVersion) ? DefaultApiVersion : apiVersion.Trim().Trim('/');
        var client = _httpClientFactory.CreateClient("extension-http-logger");
        client.BaseAddress = new Uri($"https://api.myikas.com/api/{normalizedVersion}/admin/graphql");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return client;
    }

    private static IkasOrderQuery SanitizeQuery(IkasOrderQuery query)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var limit = query.Limit <= 0 ? 50 : query.Limit;
        if (limit > 200)
            limit = 200;

        return query with
        {
            Page = page,
            Limit = limit,
            OrderNumber = query.OrderNumber?.Trim(),
            CustomerEmail = query.CustomerEmail?.Trim()
        };
    }

    private static string BuildGraphQlQuery(IkasOrderQuery query)
    {
        var orderNumberFilter = string.IsNullOrWhiteSpace(query.OrderNumber)
            ? string.Empty
            : $"orderNumber: {{ in: [\"{EscapeGraphQlString(query.OrderNumber)}\"] }}";

        var customerEmailFilter = string.IsNullOrWhiteSpace(query.CustomerEmail)
            ? string.Empty
            : $"customerEmail: {{ in: [\"{EscapeGraphQlString(query.CustomerEmail)}\"] }}";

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
      orderPackageStatus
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
        email
        firstName
        lastName
        phone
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
    }
  }
}
""";
    }

    private static string BuildEnumInFilter(string fieldName, IReadOnlyList<string>? values)
    {
        if (values is null || values.Count == 0)
            return string.Empty;

        var enumValues = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim().ToUpperInvariant())
            .ToArray();

        return enumValues.Length == 0
            ? string.Empty
            : $"{fieldName}: {{ in: [{string.Join(", ", enumValues)}] }}";
    }

    private static string BuildOrderedAtFilter(DateTime? startDate, DateTime? endDate)
    {
        if (!startDate.HasValue && !endDate.HasValue)
            return string.Empty;

        var parts = new List<string>();
        if (startDate.HasValue)
            parts.Add($"gte: {new DateTimeOffset(startDate.Value).ToUnixTimeMilliseconds()}");

        if (endDate.HasValue)
            parts.Add($"lte: {new DateTimeOffset(endDate.Value).ToUnixTimeMilliseconds()}");

        return $"orderedAt: {{ {string.Join(" ", parts)} }}";
    }

    private static string NormalizeStoreName(string storeName)
    {
        var normalizedStoreName = storeName.Trim();
        var suffix = ".myikas.com";
        if (normalizedStoreName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            normalizedStoreName = normalizedStoreName[..^suffix.Length];
        }

        return normalizedStoreName;
    }

    private static string EscapeGraphQlString(string value)
        => value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

    private static bool HasGraphQlErrors(string content, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(content))
            return false;

        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("errors", out var errorsElement) ||
                errorsElement.ValueKind != JsonValueKind.Array ||
                errorsElement.GetArrayLength() == 0)
                return false;

            var firstError = errorsElement[0];
            if (firstError.ValueKind == JsonValueKind.Object &&
                firstError.TryGetProperty("message", out var messageElement) &&
                messageElement.ValueKind == JsonValueKind.String)
            {
                error = $"İkas GraphQL hata: {messageElement.GetString()}";
                return true;
            }

            error = "İkas GraphQL hata döndürdü.";
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static int? TryResolveOrderCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            var listOrder = JsonSerializer.Deserialize<IkasOrderResponse>(json, JsonOptions)?.Data?.ListOrder;
            if (listOrder is null)
                return null;

            return listOrder.Count ?? listOrder.Data.Count;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record IkasAccessTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("token_type")] string TokenType,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
