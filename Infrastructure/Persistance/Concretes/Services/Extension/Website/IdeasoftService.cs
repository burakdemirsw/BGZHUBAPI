using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Ideasoft için temel select (okuma) operasyonları.
/// </summary>
public class IdeasoftService : IIdeasoftService
{
    private const string ProviderCode = "ideasoft";
    private const string ToolName = "ideasoft_get_orders";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<IdeasoftService> _logger;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;

    public IdeasoftService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<IdeasoftService> logger,
        IExtensionRequestLogContextAccessor contextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
        _contextAccessor = contextAccessor;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IdeasoftOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page <= 0)
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "page 1 veya daha büyük olmalıdır.");

        if (query.Limit <= 0)
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "limit 1 veya daha büyük olmalıdır.");

        if (query.StartCreatedAt.HasValue && query.EndCreatedAt.HasValue && query.StartCreatedAt.Value > query.EndCreatedAt.Value)
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "startCreatedAt, endCreatedAt değerinden büyük olamaz.");

        var isLocalContext = false;
        if (_contextAccessor.Current == null)
        {
            _contextAccessor.Set(companyId, ProviderCode, ToolName);
            isLocalContext = true;
        }

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var accessToken = credentials.Get("access_token");

            if (string.IsNullOrWhiteSpace(accessToken))
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, "access_token ayarı tanımlı değil.");

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var requestUri = $"{NormalizeBaseUrl(siteUrl)}/admin-api/orders{BuildQueryString(query)}";
            using var response = await client.GetAsync(requestUri, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"Ideasoft API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, TryResolveArrayCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ideasoft sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
        finally
        {
            if (isLocalContext)
            {
                _contextAccessor.Clear();
            }
        }
    }

    private static string NormalizeBaseUrl(string siteUrl)
    {
        var normalized = siteUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            normalized = $"https://{normalized}";

        return normalized.TrimEnd('/');
    }

    private static string BuildQueryString(IdeasoftOrderQuery query)
    {
        var parts = new List<string>
        {
            $"page={query.Page}",
            $"limit={query.Limit}"
        };

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            parts.Add($"orderNumber={Uri.EscapeDataString(query.OrderNumber)}");

        if (!string.IsNullOrWhiteSpace(query.Status))
            parts.Add($"status={Uri.EscapeDataString(query.Status)}");

        if (!string.IsNullOrWhiteSpace(query.PaymentStatus))
            parts.Add($"paymentStatus={Uri.EscapeDataString(query.PaymentStatus)}");

        if (query.StartCreatedAt.HasValue)
            parts.Add($"startCreatedAt={Uri.EscapeDataString(query.StartCreatedAt.Value.ToString("yyyy-MM-dd"))}");

        if (query.EndCreatedAt.HasValue)
            parts.Add($"endCreatedAt={Uri.EscapeDataString(query.EndCreatedAt.Value.ToString("yyyy-MM-dd"))}");

        return $"?{string.Join("&", parts)}";
    }

    private static int? TryResolveArrayCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);

            if (document.RootElement.ValueKind == JsonValueKind.Array)
                return document.RootElement.GetArrayLength();

            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("data", out var dataElement) &&
                dataElement.ValueKind == JsonValueKind.Array)
                return dataElement.GetArrayLength();
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
