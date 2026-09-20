using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Microsoft.Extensions.Logging;
using SuratCargo;
using System.Text.Json;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Sürat Kargo için GET odaklı okuma operasyonları (SOAP).
/// </summary>
public class SuratCargoService : BaseCargoService, ISuratCargoService
{
    private const string ProviderCode = "suratcargo";
    private const string ToolName = "surat_get_tracking";
    private readonly ILogger<SuratCargoService> _logger;

    public SuratCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ILogger<SuratCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor)
    {
        _logger = logger;
    }

    /// <summary>
    /// Sürat Kargo gönderi takip bilgisini referenceId ile getirir.
    /// </summary>
    public async Task<SuratTrackingResponse> GetTrackingAsync(Guid companyId, SuratTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.ReferenceId))
            throw new ArgumentException("referenceId zorunludur.", nameof(query));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var requestPayload = JsonSerializer.Serialize(query);
        SuratTrackingResponse? responseModel = null;
        string? errorMessage = null;

        try
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny(
                "api_key_go",
                "api_key_ao",
                "user_name",
                "username");
            var password = credentials.RequireAny(
                "password_go",
                "password_ao",
                "api_secret_go",
                "api_secret_ao",
                "password");
            var wsUrl = credentials.Get("ws_url");

            var endpoint = servicesSoapClient.EndpointConfiguration.servicesSoap;
            using var client = string.IsNullOrWhiteSpace(wsUrl)
                ? new servicesSoapClient(endpoint)
                : new servicesSoapClient(endpoint, wsUrl.Trim());

            var response = await client.WebSiparisKoduAsync(userName, password, query.ReferenceId.Trim());

            var gonderiler = response?.Nodes?
                .Select(node => new SuratShipmentData
                {
                    KargoNo = node.Element("HalKargoNo")?.Value ?? node.Element("KargoNo")?.Value ?? node.Element("TakipNo")?.Value,
                    Durum = node.Element("SonDurum")?.Value ?? node.Element("Durum")?.Value ?? node.Element("HareketTipi")?.Value,
                    AliciAdi = node.Element("AliciAliciAdi")?.Value ?? node.Element("AliciAdi")?.Value,
                    GondericiAdi = node.Element("GonderenSubeAdi")?.Value ?? node.Element("GondericiAdi")?.Value
                })
                .Where(x => x.KargoNo != null || x.Durum != null)
                .ToList();

            responseModel = new SuratTrackingResponse
            {
                Gonderiler = gonderiler
            };

            return responseModel;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            _logger.LogError(ex, "Sürat takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            throw;
        }
        finally
        {
            stopwatch.Stop();
            var responsePayload = responseModel != null ? JsonSerializer.Serialize(responseModel) : null;
            await LogExternalCallAsync(
                companyId,
                ProviderCode,
                ToolName,
                requestPayload,
                responsePayload,
                responseModel != null,
                errorMessage,
                stopwatch.ElapsedMilliseconds);
        }
    }
}
