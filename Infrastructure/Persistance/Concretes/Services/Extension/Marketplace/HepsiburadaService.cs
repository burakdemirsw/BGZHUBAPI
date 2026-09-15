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
/// Hepsiburada için temel select (okuma) operasyonları.
/// </summary>
public class HepsiburadaService : IHepsiburadaService
{
    private const string ProviderCode = "hepsiburada";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<HepsiburadaService> _logger;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;

    public HepsiburadaService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<HepsiburadaService> logger,
        IExtensionRequestLogContextAccessor contextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
        _contextAccessor = contextAccessor;
    }

    /// <summary>
    /// Hepsiburada siparişlerini sipariş numarası veya paket numarasına göre çeker.
    /// </summary>
    public async Task<HepsiburadaOrderListResponse?> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.OrderNumber) && string.IsNullOrWhiteSpace(query.PackageNumber))
            throw new ArgumentException("orderNumber veya packageNumber zorunludur.", nameof(query));

        var isLocalContext = false;
        if (_contextAccessor.Current == null)
        {
            _contextAccessor.Set(companyId, ProviderCode, "hepsiburada_get_orders");
            isLocalContext = true;
        }

        try
        {
            return await GetOrdersCoreAsync(
                companyId,
                BuildQueryString(query.OrderNumber, query.PackageNumber),
                cancellationToken);
        }
        finally
        {
            if (isLocalContext)
            {
                _contextAccessor.Clear();
            }
        }
    }

    private async Task<HepsiburadaOrderListResponse?> GetOrdersCoreAsync(Guid companyId, string queryString, CancellationToken cancellationToken)
    {
        try
        {
            var (content, statusCode, isSuccess) = await ExecuteApiRequestAsync(companyId, queryString, cancellationToken);

            if (!isSuccess)
                throw new InvalidOperationException($"Hepsiburada API hata: {statusCode} - {content}");

            if (string.IsNullOrWhiteSpace(content))
                return null;

            var response = JsonSerializer.Deserialize<HepsiburadaOrderListResponse>(content, JsonOptions);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsiburada sipariş listesi select başarısız. CompanyId={CompanyId}", companyId);
            throw;
        }
    }

    private async Task<(string Content, int StatusCode, bool IsSuccess)> ExecuteApiRequestAsync(Guid companyId, string queryString, CancellationToken cancellationToken)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var sellerId = credentials.Require("seller_id");
        var apiKey = credentials.Require("api_key");
        var userAgent = credentials.Require("user_agent");

        using var client = _httpClientFactory.CreateClient("extension-http-logger");
        var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{sellerId}:{apiKey}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        var url = $"https://mpop.hepsiburada.com/order/merchantid/{Uri.EscapeDataString(sellerId)}{queryString}";
        using var response = await client.GetAsync(url, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        return (content, (int)response.StatusCode, response.IsSuccessStatusCode);
    }

    private static string BuildQueryString(string? orderNumber, string? packageNumber)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(orderNumber))
            parts.Add($"orderNumber={Uri.EscapeDataString(orderNumber.Trim())}");

        if (!string.IsNullOrWhiteSpace(packageNumber))
            parts.Add($"packageNumber={Uri.EscapeDataString(packageNumber.Trim())}");

        return $"?{string.Join("&", parts)}";
    }
}

