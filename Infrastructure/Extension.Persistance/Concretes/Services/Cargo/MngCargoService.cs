using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// MNG Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class MngCargoService : BaseCargoService, IMngCargoService
{
    private const string ProviderCode = "mngcargo";
    private const string ToolName = "mng_get_package_status";
    private readonly ILogger<MngCargoService> _logger;

    public MngCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ILogger<MngCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, httpClientFactory)
    {
        _logger = logger;
    }

    /// <summary>
    /// MNG gönderi durumunu shipmentId ile getirir.
    /// </summary>
    public async Task<MngPackageStatusResponse> GetPackageStatusAsync(Guid companyId, MngPackageStatusQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.ShipmentId))
            throw new ArgumentException("shipmentId zorunludur.", nameof(query));

        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(companyId, ProviderCode, ToolName);
            isLocalContext = true;
        }

        try
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var apiKey = credentials.Require("api_key");
            var apiSecret = credentials.Require("api_secret");
            var customerNumber = credentials.Require("customer_number");
            var password = credentials.Require("password");

            var token = await CreateTokenAsync(apiKey, apiSecret, customerNumber, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException("MNG token alınamadı.");

            var headers = new Dictionary<string, string>
            {
                { "X-IBM-Client-Id", apiKey.Trim() },
                { "X-IBM-Client-Secret", apiSecret }
            };
            var authHeader = new AuthenticationHeaderValue("Bearer", token);

            var requestUrl = $"https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/getshipmentstatus/{Uri.EscapeDataString(query.ShipmentId.Trim())}";
            var content = await SendRequestAsync(requestUrl, HttpMethod.Get, null, headers, authHeader, cancellationToken);

            var statuses = JsonSerializer.Deserialize<List<MngShipmentStatus>>(content);

            return new MngPackageStatusResponse
            {
                Statuses = statuses,
                RawJson = content
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MNG paket durum sorgusu başarısız. CompanyId={CompanyId}", companyId);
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

    private async Task<string?> CreateTokenAsync(string apiKey, string apiSecret, string customerNumber, string password, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>
        {
            { "X-IBM-Client-Id", apiKey.Trim() },
            { "X-IBM-Client-Secret", apiSecret }
        };

        var payload = JsonSerializer.Serialize(new
        {
            CustomerNumber = customerNumber,
            Password = password,
            IdentityType = 1
        });

        try
        {
            var content = await SendRequestAsync("https://api.mngkargo.com.tr/mngapi/api/token", HttpMethod.Post, payload, headers, null, cancellationToken);
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("jwt", out var jwtElement) &&
                jwtElement.ValueKind == JsonValueKind.String)
            {
                return jwtElement.GetString();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MNG token alma api çağrısı başarısız.");
        }

        return null;
    }
}
