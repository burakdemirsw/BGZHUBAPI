using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Hepsijet için GET odaklı okuma operasyonları.
/// </summary>
public class HepsijetCargoService : BaseCargoService, IHepsijetCargoService
{
    private const string ProviderCode = "hepsijetcargo";
    private const string ToolName = "hepsijet_get_tracking";
    private const string TokenUrl = "https://integration.hepsijet.com/auth/getToken";
    private const string TrackUrl = "https://integration.hepsijet.com/delivery/integration/track";
    private readonly ILogger<HepsijetCargoService> _logger;

    public HepsijetCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ILogger<HepsijetCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, httpClientFactory)
    {
        _logger = logger;
    }

    /// <summary>
    /// Hepsijet takip bilgisini barkod ile getirir.
    /// </summary>
    public async Task<HepsijetTrackingData> GetTrackingAsync(Guid companyId, HepsijetTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.Barcode))
            throw new ArgumentException("barcode zorunludur.", nameof(query));

        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(companyId, ProviderCode, ToolName);
            isLocalContext = true;
        }

        try
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny("user_name", "username");
            var password = credentials.Require("password");

            var token = await GetTokenAsync(userName, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException("Hepsijet token alınamadı.");

            var headers = new Dictionary<string, string>
            {
                { "X-Auth-Token", token }
            };

            // Hepsijet gövde alanlarını camelCase bekler; HepsijetTrackingRequest üzerindeki JsonPropertyName bunu sağlar.
            var request = new HepsijetTrackingRequest
            {
                Barcodes = [query.Barcode.Trim()],
                IsTrackAdded = true
            };

            var content = await SendRequestAsync(
                TrackUrl,
                HttpMethod.Post,
                JsonSerializer.Serialize(request),
                headers,
                null,
                cancellationToken);

            var trackingData = JsonSerializer.Deserialize<HepsijetTrackingData>(content);
            return trackingData ?? new HepsijetTrackingData();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsijet takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            throw;
        }
        finally
        {
            if (isLocalContext)
            {
                ContextAccessor.Clear();
            }
        }
    }

    private async Task<string?> GetTokenAsync(string userName, string password, CancellationToken cancellationToken)
    {
        var authToken = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
        var authHeader = new AuthenticationHeaderValue("Basic", authToken);

        try
        {
            var content = await SendRequestAsync(
                TokenUrl,
                HttpMethod.Get,
                null,
                null,
                authHeader,
                cancellationToken);

            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!document.RootElement.TryGetProperty("data", out var dataElement) || dataElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!dataElement.TryGetProperty("token", out var tokenElement) || tokenElement.ValueKind != JsonValueKind.String)
                return null;

            return tokenElement.GetString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsijet token alma api çağrısı başarısız.");
        }

        return null;
    }
}
