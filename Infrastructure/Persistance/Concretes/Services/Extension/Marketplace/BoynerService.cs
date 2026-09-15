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

public class BoynerService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    ILogger<BoynerService> logger) : IBoynerService
{
    private const string ProviderCode = "boyner";
    private const string DefaultBaseUrl = "https://merchantapi.boyner.com.tr/sapigw";
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<BoynerOrderResponse?> GetOrdersAsync(Guid companyId, BoynerOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate > query.EndDate)
            throw new ArgumentException("startDate, endDate değerinden büyük olamaz.", nameof(query));

        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, "boyner_get_orders");
            isLocalContext = true;
        }

        try
        {
            return await SendRequestAsync<BoynerOrderResponse>(
                companyId,
                (baseUrl, sellerId) => BuildOrdersEndpoint(baseUrl, sellerId, query),
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Boyner sipariş select başarısız. CompanyId={CompanyId}", companyId);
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
    /// Credential alma, HTTP yetkilendirme ve GET isteği gönderme adımlarını tek noktada birleştirir.
    /// </summary>
    private async Task<T?> SendRequestAsync<T>(Guid companyId, Func<string, string, string> endpointBuilder, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var sellerId = credentials.Require("seller_id");
        var clientId = credentials.Get("client_id") ?? credentials.Get("api_key");
        var clientSecret = credentials.Get("client_secret") ?? credentials.Get("api_secret");

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException("client_id/client_secret veya api_key/api_secret ayarları zorunludur.");

        var baseUrl = credentials.Get("base_url") ?? credentials.Get("siteurl") ?? DefaultBaseUrl;
        var userAgent = credentials.Get("user_agent") ?? $"{sellerId} - SelfIntegration";

        using var client = httpClientFactory.CreateClient("extension-http-logger");
        var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        var endpoint = endpointBuilder(baseUrl, sellerId);
        using var response = await client.GetAsync(endpoint, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Boyner API hata: {(int)response.StatusCode} - {content}");

        return string.IsNullOrWhiteSpace(content) ? default : JsonSerializer.Deserialize<T>(content, JsonOptions);
    }

    private static string BuildOrdersEndpoint(string baseUrl, string sellerId, BoynerOrderQuery query)
    {
        var normalizedBaseUrl = NormalizeBaseUrl(baseUrl);
        var queryParams = new List<string>
        {
            $"page={Math.Max(0, query.Page)}",
            $"size={(query.Size <= 0 ? 50 : query.Size)}"
        };

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            queryParams.Add($"orderNumber={Uri.EscapeDataString(query.OrderNumber.Trim())}");

        if (!string.IsNullOrWhiteSpace(query.Status))
            queryParams.Add($"shipmentPackageStatus={Uri.EscapeDataString(query.Status.Trim())}");

        if (query.StartDate.HasValue)
            queryParams.Add($"startDate={ToUnixTimeMilliseconds(query.StartDate.Value)}");

        if (query.EndDate.HasValue)
            queryParams.Add($"endDate={ToUnixTimeMilliseconds(query.EndDate.Value)}");

        return $"{normalizedBaseUrl}/suppliers/{Uri.EscapeDataString(sellerId)}/orders?{string.Join("&", queryParams)}";
    }

    private static string NormalizeBaseUrl(string baseUrl)
    {
        var normalized = string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            normalized = $"https://{normalized}";
        }

        return normalized.TrimEnd('/');
    }

    private static long ToUnixTimeMilliseconds(DateTime dateTime) =>
        new DateTimeOffset(dateTime, TurkeyOffset).ToUnixTimeMilliseconds();
}