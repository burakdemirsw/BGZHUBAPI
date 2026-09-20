using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website;
/// <summary>
/// Ideasoft için temel select (okuma) operasyonları.
/// </summary>
public class IdeasoftService : IIdeasoftService
{
    private const string ProviderCode = "ideasoft";
    private const string OrdersToolName = "ideasoft_get_orders";
    private const string CustomersToolName = "ideasoft_get_customers";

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

    public Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IdeasoftOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page <= 0)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, OrdersToolName, "page 1 veya daha büyük olmalıdır."));

        if (query.Limit <= 0)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, OrdersToolName, "limit 1 veya daha büyük olmalıdır."));

        if (query.StartCreatedAt.HasValue && query.EndCreatedAt.HasValue && query.StartCreatedAt.Value > query.EndCreatedAt.Value)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, OrdersToolName, "startCreatedAt, endCreatedAt değerinden büyük olamaz."));

        return ExecuteGetAsync(companyId, OrdersToolName, $"/admin-api/orders{BuildOrderQueryString(query)}", cancellationToken);
    }

    /// <summary>
    /// CustomerId verilirse tekil kayıt (/admin-api/customers/{id}), aksi halde filtrelerle sayfalı liste çekilir.
    /// </summary>
    public Task<MarketplaceToolResult> GetCustomersAsync(Guid companyId, IdeasoftCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.CustomerId is > 0)
            return ExecuteGetAsync(companyId, CustomersToolName, $"/admin-api/customers/{query.CustomerId.Value}", cancellationToken);

        if (query.Page <= 0)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, CustomersToolName, "page 1 veya daha büyük olmalıdır."));

        if (query.Limit <= 0)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, CustomersToolName, "limit 1 veya daha büyük olmalıdır."));

        return ExecuteGetAsync(companyId, CustomersToolName, $"/admin-api/customers{BuildCustomerQueryString(query)}", cancellationToken);
    }

    /// <summary>
    /// Credential çözümleme, Bearer yetkilendirme ve GET isteğini tek noktada toplar; hata durumunda Fail döner.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteGetAsync(Guid companyId, string toolName, string relativePath, CancellationToken cancellationToken)
    {
        var isLocalContext = false;
        if (_contextAccessor.Current == null)
        {
            _contextAccessor.Set(companyId, ProviderCode, toolName);
            isLocalContext = true;
        }

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var accessToken = credentials.Get("access_token");

            if (string.IsNullOrWhiteSpace(accessToken))
                return MarketplaceToolResult.Fail(ProviderCode, toolName, "access_token ayarı tanımlı değil.");

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var requestUri = $"{NormalizeBaseUrl(siteUrl)}{relativePath}";
            using var response = await client.GetAsync(requestUri, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Ideasoft API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, toolName, content, TryResolveArrayCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ideasoft select başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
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

    private static string BuildOrderQueryString(IdeasoftOrderQuery query)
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

    // Ideasoft liste endpoint'leri alan adıyla eşitlik filtresi ve "q" ile serbest metin arama kabul eder.
    private static string BuildCustomerQueryString(IdeasoftCustomerQuery query)
    {
        var parts = new List<string>
        {
            $"page={query.Page}",
            $"limit={query.Limit}"
        };

        if (!string.IsNullOrWhiteSpace(query.Email))
            parts.Add($"email={Uri.EscapeDataString(query.Email.Trim())}");

        if (!string.IsNullOrWhiteSpace(query.Phone))
            parts.Add($"phone={Uri.EscapeDataString(query.Phone.Trim())}");

        if (!string.IsNullOrWhiteSpace(query.Search))
            parts.Add($"q={Uri.EscapeDataString(query.Search.Trim())}");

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
