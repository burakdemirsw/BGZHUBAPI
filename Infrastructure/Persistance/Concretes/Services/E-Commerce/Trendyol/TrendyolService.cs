using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Application.Constants;
using Application.Repositories;
using Application.Services;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services;

/// <summary>
/// Trendyol marketplace entegrasyon servisi.
/// Basic Auth ile HttpClient oluşturur ve Trendyol API bağlantısını test eder.
/// </summary>
public class TrendyolService : ITrendyolService
{
    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;
    private readonly IHttpClientFactory _httpClientFactory;

    public TrendyolService(
        IIntegrationPropertyRepository integrationPropertyRepository,
        IHttpClientFactory httpClientFactory)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
        _httpClientFactory = httpClientFactory;
    }

    /// <summary>
    /// Trendyol API için Basic Auth ve User-Agent header'ları ayarlanmış HttpClient döndürür.
    /// IntegrationProperties'den ApiKey, ApiSecret ve SupplierId değerlerini okur.
    /// </summary>
    public async Task<HttpClient> GetTrendyolClientAsync(Guid integrationUserId, Guid companyId)
    {
        var properties = await _integrationPropertyRepository
            .GetWhere(p => p.IntegrationUserId == integrationUserId && p.CompanyId == companyId, tracking: false)
            .ToListAsync();

        var apiKey = properties.FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolApiKey.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol ApiKey bulunamadı.");

        var apiSecret = properties.FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolApiSecret.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol ApiSecret bulunamadı.");

        var supplierId = properties.FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolSupplierId.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol SupplierId bulunamadı.");

        var client = _httpClientFactory.CreateClient("Trendyol");

        string authorizationHeader = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", authorizationHeader);

        client.DefaultRequestHeaders.Add("User-Agent", $"{supplierId}-SelfIntegration");

        return client;
    }

    /// <summary>
    /// Trendyol API bağlantısını test eder (supplier bilgisi sorgusu).
    /// </summary>
    public async Task<bool> TestTrendyolAsync(Guid integrationUserId, Guid companyId)
    {
        try
        {
            var properties = await _integrationPropertyRepository
                .GetWhere(p => p.IntegrationUserId == integrationUserId && p.CompanyId == companyId, tracking: false)
                .ToListAsync();

            var supplierId = properties.FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolSupplierId.ToKey())?.Value;

            if (string.IsNullOrWhiteSpace(supplierId))
                return false;

            using var client = await GetTrendyolClientAsync(integrationUserId, companyId);
            var response = await client.GetAsync($"https://api.trendyol.com/sapigw/suppliers/{supplierId}/products?page=0&size=1");

            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
