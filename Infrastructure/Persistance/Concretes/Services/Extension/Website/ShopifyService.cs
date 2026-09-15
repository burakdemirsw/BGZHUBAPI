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
public class ShopifyService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    ILogger<ShopifyService> logger) : IShopifyService
{
    private const string ProviderCode = "shopify";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Shopify siparişini veritabanı ID'si veya Sipariş Numarası (örn: 4923) ile getirir.
    /// </summary>
    public async Task<ShopifyOrder?> GetOrdersAsync(Guid companyId, ShopifyOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.OrderId);

        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, "shopify_get_orders");
            isLocalContext = true;
        }

        try
        {
            var sanitizedQuery = SanitizeQuery(query);
            var graphQlQuery = BuildOrderByIdGraphQlQuery(sanitizedQuery);

            var (isSuccess, content, errorMessage) = await RunGraphQlQueryAsync(companyId, graphQlQuery, cancellationToken);
            if (!isSuccess)
            {
                logger.LogError("Shopify sipariş select başarısız. CompanyId={CompanyId}, Error={Error}", companyId, errorMessage);
                return null;
            }

            return ExtractOrderFromResponse(content);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Shopify sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return null;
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
    /// Merkezi GraphQL istek ve hata yönetimi metodu.
    /// </summary>
    private async Task<(bool IsSuccess, string Content, string? ErrorMessage)> RunGraphQlQueryAsync(
        Guid companyId,
        string graphQlQuery,
        CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var shop = credentials.Require("shop");
        var accessToken = credentials.Require("access_token");
        var apiVersion = credentials.Require("api_version");

        using var client = CreateClient(shop, accessToken, apiVersion);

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
            return (false, content, $"Shopify API hata: {(int)response.StatusCode} - {content}");

        if (HasGraphQlErrors(content, out var graphQlError))
            return (false, content, graphQlError);

        return (true, content, null);
    }

    private HttpClient CreateClient(string shop, string accessToken, string apiVersion)
    {
        var normalizedShop = shop.Trim();
        if (!normalizedShop.Contains('.', StringComparison.Ordinal))
            normalizedShop = $"{normalizedShop}.myshopify.com";

        var normalizedVersion = apiVersion.Trim().Trim('/');

        var client = httpClientFactory.CreateClient("extension-http-logger");
        client.BaseAddress = new Uri($"https://{normalizedShop}/admin/api/{normalizedVersion}/graphql.json");
        client.DefaultRequestHeaders.Add("X-Shopify-Access-Token", accessToken.Trim());
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return client;
    }

    private static ShopifyOrderQuery SanitizeQuery(ShopifyOrderQuery query)
    {
        return query with
        {
            OrderId = query.OrderId?.Trim() ?? string.Empty,
            Limit = 1
        };
    }
    private static string BuildOrderByIdGraphQlQuery(ShopifyOrderQuery query)
    {
        var orderId = query.OrderId?.Replace("\"", "\\\"", StringComparison.Ordinal) ?? string.Empty;

        const string orderFields = """
        id
        name
        createdAt
        processedAt
        cancelledAt
        updatedAt
        displayFulfillmentStatus
        displayFinancialStatus
        currencyCode

        subtotalPriceSet { shopMoney { amount currencyCode } }
        totalPriceSet { shopMoney { amount currencyCode } }
        currentSubtotalPriceSet { shopMoney { amount currencyCode } }
        currentTotalPriceSet { shopMoney { amount currencyCode } }
        totalShippingPriceSet { shopMoney { amount currencyCode } }
        totalTaxSet { shopMoney { amount currencyCode } }

        customer {
          id
          displayName
          defaultEmailAddress { emailAddress }
        }

        shippingAddress {
          name
          address1
          address2
          city
          province
          provinceCode
          country
          countryCodeV2
          zip
          phone
        }

        billingAddress {
          name
          address1
          address2
          city
          province
          provinceCode
          country
          countryCodeV2
          zip
          phone
        }

        lineItems(first: 50) {
          nodes {
            id
            name
            sku
            quantity
            requiresShipping
            originalUnitPriceSet { shopMoney { amount currencyCode } }
            taxLines {
              rate
              title
              channelLiable
              priceSet { shopMoney { amount currencyCode } }
            }
            fulfillmentStatus # (deprecated uyarısı var; ileride FulfillmentOrderLineItem tarafına geçebilirsin)
          }
        }

        shippingLines(first: 50) {
          nodes {
            code
            originalPriceSet { shopMoney { amount currencyCode } }
            taxLines {
              rate
              title
              priceSet { shopMoney { amount currencyCode } }
            }
          }
        }
        """;

        // 1. Veritabanı ID'si veya GID formatı (örn: gid://... veya 5891234567)
        if (orderId.StartsWith("gid://", StringComparison.OrdinalIgnoreCase) ||
            (long.TryParse(orderId, out var parsedId) && parsedId > 99999999))
        {
            var formattedGid = orderId.StartsWith("gid://", StringComparison.OrdinalIgnoreCase)
                ? orderId
                : $"gid://shopify/Order/{orderId}";

            return $$"""
        {
          order(id: "{{formattedGid}}") {
            {{orderFields}}
          }
        }
        """;
        }

        // 2. Sipariş Numarası (örn: 4923 veya #4923)
        var searchName = orderId.StartsWith("#", StringComparison.Ordinal) ? orderId : $"#{orderId}";

        return $$"""
    {
      orders(first: 1, query: "name:{{searchName}}") {
        nodes {
          {{orderFields}}
        }
      }
    }
    """;
    }
    private static ShopifyOrder? ExtractOrderFromResponse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement.GetProperty("data");

            // 1. order(id: ...) yanıtı geldiyse
            if (root.TryGetProperty("order", out var orderElement) && orderElement.ValueKind != JsonValueKind.Null)
            {
                return JsonSerializer.Deserialize<ShopifyOrder>(orderElement.GetRawText(), JsonOptions);
            }

            // 2. orders(query: "name:#4923") yanıtı geldiyse
            if (root.TryGetProperty("orders", out var ordersElement) &&
                ordersElement.TryGetProperty("nodes", out var nodesElement) &&
                nodesElement.ValueKind == JsonValueKind.Array &&
                nodesElement.GetArrayLength() > 0)
            {
                return JsonSerializer.Deserialize<ShopifyOrder>(nodesElement[0].GetRawText(), JsonOptions);
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static bool HasGraphQlErrors(string content, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(content)) return false;

        try
        {
            using var document = JsonDocument.Parse(content);
            if (!document.RootElement.TryGetProperty("errors", out var errorsElement) || errorsElement.ValueKind != JsonValueKind.Array)
                return false;

            var messages = new List<string>();
            foreach (var item in errorsElement.EnumerateArray())
            {
                if (item.TryGetProperty("message", out var msgElement) && msgElement.ValueKind == JsonValueKind.String)
                {
                    var msg = msgElement.GetString();
                    if (!string.IsNullOrWhiteSpace(msg))
                        messages.Add(msg);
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
}