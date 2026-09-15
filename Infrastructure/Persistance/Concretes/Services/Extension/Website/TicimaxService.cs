using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;
using TicimaxOrderService;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Ticimax için temel select (okuma) operasyonları.
/// </summary>
public class TicimaxService(
    IMarketplaceCredentialProvider credentialProvider,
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

        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = CreateClient(siteUrl);
            var filtre = BuildSelectOrderFilter(query, includeDetails: true);
            var sayfalama = BuildSelectOrderPaging(query);

            var siparisler = await client.SelectSiparisAsync(webServiceCode, filtre, sayfalama);
            return siparisler is { Count: > 0 } ? siparisler[0] : null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ticimax sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return null;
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
            SiralamaDegeri = "id",
            SiralamaYonu = "Desc"
        };
    }

    private static SiparisServisClient CreateClient(string siteUrl)
    {
        var endpoint = BuildEndpoint(siteUrl, "SiparisServis.svc");
        var binding = new BasicHttpBinding(BasicHttpSecurityMode.Transport)
        {
            Security = { Transport = { ClientCredentialType = HttpClientCredentialType.None } },
            MaxReceivedMessageSize = 104_857_600,
            OpenTimeout = TimeSpan.FromMinutes(2),
            CloseTimeout = TimeSpan.FromMinutes(2),
            SendTimeout = TimeSpan.FromMinutes(2),
            ReceiveTimeout = TimeSpan.FromMinutes(2)
        };

        return new SiparisServisClient(binding, new EndpointAddress(endpoint));
    }
}