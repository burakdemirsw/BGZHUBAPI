using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Application.Repositories;
using Microsoft.Extensions.Logging;
using TicimaxOrderService;
using System.Text.Json;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Ticimax için temel select (okuma) operasyonları.
/// </summary>
public class TicimaxService(
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogRepository extensionRequestLogRepository,
    ILogger<TicimaxService> logger) : ITicimaxService
{
    private const string ProviderCode = "ticimax";

    public Task<WebSiparis?> GetOrderByOrderIdAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default)
    {
        if (orderId <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderId), "orderId 0'dan büyük olmalıdır.");

        return ExecuteSelectSiparisAsync(companyId, new TicimaxOrderQuery(OrderId: orderId, Page: 1, PageSize: 1), cancellationToken);
    }

    public Task<WebSiparis?> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);

        return ExecuteSelectSiparisAsync(companyId, new TicimaxOrderQuery(OrderNumber: orderNumber.Trim(), Page: 1, PageSize: 1), cancellationToken);
    }

    private async Task<WebSiparis?> ExecuteSelectSiparisAsync(
        Guid companyId,
        TicimaxOrderQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var requestPayload = JsonSerializer.Serialize(query);
        WebSiparis? result = null;
        string? errorMessage = null;

        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = CreateClient(siteUrl);
            var filtre = BuildSelectOrderFilter(query, includeDetails: true);
            var sayfalama = BuildSelectOrderPaging(query);

            var siparisler = await client.SelectSiparisAsync(webServiceCode, filtre, sayfalama);
            result = siparisler is { Count: > 0 } ? siparisler[0] : null;
            return result;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            logger.LogError(ex, "Ticimax sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return null;
        }
        finally
        {
            stopwatch.Stop();
            var responsePayload = result != null ? JsonSerializer.Serialize(result) : null;
            try
            {
                var now = DateTime.UtcNow;
                var startedAt = now.AddMilliseconds(-stopwatch.ElapsedMilliseconds);
                var log = new Domain.Entities.ExtensionRequestLog
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    ProviderCode = ProviderCode,
                    ToolName = "ticimax_get_orders",
                    RequestJson = requestPayload,
                    ResponseJson = responsePayload != null && responsePayload.Length > 10000 ? responsePayload.Substring(0, 10000) : responsePayload,
                    IsSuccess = result != null,
                    ErrorMessage = errorMessage != null && errorMessage.Length > 1000 ? errorMessage.Substring(0, 1000) : errorMessage,
                    RowCount = result != null ? 1 : 0,
                    DurationMs = stopwatch.ElapsedMilliseconds,
                    CreatedDate = startedAt,
                    UpdatedDate = now
                };
                await extensionRequestLogRepository.AddAsync(log);
                await extensionRequestLogRepository.SaveChangesAsync();
            }
            catch
            {
                // Swallowed
            }
        }
    }

    private static string BuildEndpoint(string siteUrl, string servicePath)
    {
        var normalized = siteUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            normalized = $"https://{normalized}";

        return $"{normalized.TrimEnd('/')}/Servis/{servicePath}";
    }

    private static WebSiparisFiltre BuildSelectOrderFilter(TicimaxOrderQuery query, bool includeDetails) =>
        new()
        {
            SiparisTarihiBas = query.StartDate,
            SiparisTarihiSon = query.EndDate,
            EntegrasyonAktarildi = -1,
            EntegrasyonParams = new WebSiparisEntegrasyon { EntegrasyonParamsAktif = true },
            IptalEdilmisUrunler = true,
            OdemeDurumu = -1,
            OdemeTipi = -1,
            SiparisDurumu = -1,
            SiparisID = query.OrderId is > 0 ? query.OrderId.Value : -1,
            TedarikciID = -1,
            UyeID = -1,
            SiparisNo = query.OrderNumber ?? string.Empty,
            UrunGetir = includeDetails,
            OdemeGetir = includeDetails
        };

    private static WebSiparisSayfalama BuildSelectOrderPaging(TicimaxOrderQuery query)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? 25 : query.PageSize;

        return new WebSiparisSayfalama
        {
            BaslangicIndex = (page - 1) * pageSize,
            KayitSayisi = pageSize,
        };
    }

    private static SiparisServisClient CreateClient(string siteUrl)
    {
        var address = BuildEndpoint(siteUrl, "SiparisServis.svc");
        var binding = new BasicHttpBinding
        {
            MaxBufferSize = int.MaxValue,
            MaxReceivedMessageSize = int.MaxValue,
            ReaderQuotas = XmlDictionaryReaderQuotas.Max,
            AllowCookies = true
        };

        if (address.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            binding.Security.Mode = BasicHttpSecurityMode.Transport;

        return new SiparisServisClient(binding, new EndpointAddress(address));
    }
}