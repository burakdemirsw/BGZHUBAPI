using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// İkas için temel select (okuma) operasyonları.
/// </summary>
public class IkasQueryService : IIkasQueryService
{
    private const string ProviderCode = MarketplaceProviders.Ikas;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<IkasQueryService> _logger;

    public IkasQueryService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<IkasQueryService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var storeName = credentials.Require(MarketplaceSettingKeys.StoreName);
            var apiKey = credentials.Require(MarketplaceSettingKeys.ApiKey);
            var apiSecret = credentials.Require(MarketplaceSettingKeys.ApiSecret);
            var authorizedAppId = credentials.Require(MarketplaceSettingKeys.AuthorizedAppId);

            using var client = _httpClientFactory.CreateClient();
            var endpoint = $"https://{storeName}.myikas.com/api/admin/graphql";

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(BuildGraphQlRequest(query), Encoding.UTF8, "application/json")
            };

            request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
            request.Headers.TryAddWithoutValidation("x-api-secret", apiSecret);
            request.Headers.TryAddWithoutValidation("x-authorized-app-id", authorizedAppId);

            using var response = await client.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, "ikas_get_orders", $"İkas API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, "ikas_get_orders", content, TryResolveOrderNodeCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "İkas sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, "ikas_get_orders", ex.Message);
        }
    }

    private static string BuildGraphQlRequest(IkasOrderQuery query)
    {
        var graphQlQuery =
            "query GetOrders($page:Int!, $limit:Int!, $orderNumber:String, $customerEmail:String) { " +
            "orders(page:$page, limit:$limit, orderNumber:$orderNumber, customerEmail:$customerEmail) { nodes { id orderNumber customerEmail createdAt } totalCount } }";

        var payload = new
        {
            query = graphQlQuery,
            variables = new
            {
                page = query.Page,
                limit = query.Limit,
                orderNumber = query.OrderNumber,
                customerEmail = query.CustomerEmail
            }
        };

        return JsonSerializer.Serialize(payload);
    }

    private static int? TryResolveOrderNodeCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!document.RootElement.TryGetProperty("data", out var dataElement) || dataElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!dataElement.TryGetProperty("orders", out var ordersElement) || ordersElement.ValueKind != JsonValueKind.Object)
                return null;

            if (ordersElement.TryGetProperty("nodes", out var nodesElement) && nodesElement.ValueKind == JsonValueKind.Array)
                return nodesElement.GetArrayLength();
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
