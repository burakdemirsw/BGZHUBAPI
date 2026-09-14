using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Shopify için temel select (okuma) operasyonları.
/// </summary>
public class ShopifyService : IShopifyService
{
    private const string ProviderCode = MarketplaceProviders.Shopify;
    private const string ToolName = "shopify_get_orders";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<ShopifyService> _logger;

    public ShopifyService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<ShopifyService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// Shopify siparişlerini filtre parametreleri ile getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, ShopifyOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var shop = credentials.Require(MarketplaceSettingKeys.Shop);
            var accessToken = credentials.Require(MarketplaceSettingKeys.AccessToken);
            var apiVersion = credentials.Require(MarketplaceSettingKeys.ApiVersion);

            using var client = CreateClient(shop, accessToken, apiVersion);

            var sanitizedQuery = SanitizeQuery(query);
            var graphQlQuery = BuildOrdersGraphQlQuery(sanitizedQuery);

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
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"Shopify API hata: {(int)response.StatusCode} - {content}");

            if (HasGraphQlErrors(content, out var graphQlError))
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, graphQlError);

            var rowCount = TryResolveOrdersCount(content);
            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, rowCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Shopify sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private HttpClient CreateClient(string shop, string accessToken, string apiVersion)
    {
        var normalizedShop = shop.Trim();
        var normalizedVersion = apiVersion.Trim().Trim('/');

        if (!normalizedShop.Contains('.', StringComparison.Ordinal))
            normalizedShop = $"{normalizedShop}.myshopify.com";

        var client = _httpClientFactory.CreateClient();
        client.BaseAddress = new Uri($"https://{normalizedShop}/admin/api/{normalizedVersion}/graphql.json");
        client.DefaultRequestHeaders.Add("X-Shopify-Access-Token", accessToken.Trim());
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return client;
    }

    private static ShopifyOrderQuery SanitizeQuery(ShopifyOrderQuery query)
    {
        var limit = query.Limit;
        if (limit <= 0)
            limit = 50;

        if (limit > 250)
            limit = 250;

        return query with
        {
            Limit = limit,
            FinancialStatus = query.FinancialStatus?.Trim(),
            OrderStatus = query.OrderStatus?.Trim()
        };
    }

    private static string BuildOrdersGraphQlQuery(ShopifyOrderQuery query)
    {
        var filters = new List<string>();

        if (query.OrderNumber.HasValue)
        {
            filters.Add($"name:#{query.OrderNumber.Value}");
        }
        else
        {
            if (query.StartDate.HasValue)
                filters.Add($"created_at:>={query.StartDate.Value.ToUniversalTime():O}");

            if (query.EndDate.HasValue)
                filters.Add($"created_at:<={query.EndDate.Value.ToUniversalTime():O}");
        }

        if (!string.IsNullOrWhiteSpace(query.FinancialStatus))
            filters.Add($"financial_status:{query.FinancialStatus.ToLowerInvariant()}");

        if (!string.IsNullOrWhiteSpace(query.OrderStatus))
            filters.Add($"status:{query.OrderStatus.ToLowerInvariant()}");

        var searchQuery = string.Join(" ", filters).Replace("\"", "\\\"");

        return $$"""
{
  orders(first: {{query.Limit}}, query: "{{searchQuery}}") {
    edges {
      node {
        id
        name
        number
        createdAt
        updatedAt
        displayFinancialStatus
        displayFulfillmentStatus
        email
        phone
        note
        tags
        currencyCode
        totalPriceSet {
          shopMoney {
            amount
            currencyCode
          }
        }
        customer {
          id
          firstName
          lastName
          email
          phone
        }
        lineItems(first: 50) {
          edges {
            node {
              id
              title
              variantTitle
              quantity
              sku
            }
          }
        }
      }
    }
    pageInfo {
      hasNextPage
      endCursor
    }
  }
}
""";
    }

    private static bool HasGraphQlErrors(string content, out string error)
    {
        error = string.Empty;

        try
        {
            using var document = JsonDocument.Parse(content);
            if (!document.RootElement.TryGetProperty("errors", out var errorsElement) || errorsElement.ValueKind != JsonValueKind.Array)
                return false;

            var messages = new List<string>();
            foreach (var item in errorsElement.EnumerateArray())
            {
                if (item.TryGetProperty("message", out var messageElement) && messageElement.ValueKind == JsonValueKind.String)
                {
                    var message = messageElement.GetString();
                    if (!string.IsNullOrWhiteSpace(message))
                        messages.Add(message);
                }
            }

            if (messages.Count == 0)
                return false;

            error = $"Shopify GraphQL hatası: {string.Join("; ", messages)}";
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static int? TryResolveOrdersCount(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        try
        {
            var response = JsonSerializer.Deserialize<ShopifyOrdersCountResponse>(content, JsonOptions);
            return response?.Data?.Orders?.Edges?.Count;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record ShopifyOrdersCountResponse(ShopifyOrdersData? Data);

    private sealed record ShopifyOrdersData(ShopifyOrdersConnection? Orders);

    private sealed record ShopifyOrdersConnection(List<ShopifyOrderEdge>? Edges);

    private sealed record ShopifyOrderEdge(object? Node);
}
