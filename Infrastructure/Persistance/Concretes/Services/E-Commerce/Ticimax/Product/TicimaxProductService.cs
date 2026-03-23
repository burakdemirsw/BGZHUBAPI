using Application.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using TicimaxProductService;

namespace ExternalServices.Ticimax.Product;

/// <summary>
/// Ticimax ürün işlemleri servisi.
/// </summary>
public class TicimaxProductIntegrationService : ITicimaxProductService
{
    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;

    private const string KeyWebServisKodu = "Web_Servis_Kodu";
    private const string KeyAlanAdi = "Alan_Adı";

    public TicimaxProductIntegrationService(
        IIntegrationPropertyRepository integrationPropertyRepository)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
    }

    /// <inheritdoc/>
    public async Task<TicimaxGetProductResult> GetProductByBarcodeAsync(
        Guid integrationUserId,
        Guid companyId,
        string barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return new TicimaxGetProductResult(false, "Barkod değeri boş olamaz.", null);

        try
        {
            var connectionInfo = await GetConnectionInfoAsync(companyId, integrationUserId);
            if (connectionInfo is null)
                return new TicimaxGetProductResult(false, "Ticimax bağlantı bilgileri bulunamadı (Web_Servis_Kodu veya Alan_Adı eksik).", null);

            var filtre = new VaryasyonFiltre
            {
                Barkod = barcode,
                Aktif = -1
            };

            var sayfalama = new UrunSayfalama
            {
                BaslangicIndex = 0,
                KayitSayisi = 1,
                KayitSayisinaGoreGetir = true,
                SiralamaDegeri = "ID",
                SiralamaYonu = "DESC"
            };

            var varyasyonAyar = new SelectVaryasyonAyar
            {
                KategoriGetir = false
            };

            using var client = CreateClient(connectionInfo.BaseUrl);
            var result = await client.SelectVaryasyonAsync(
                connectionInfo.ClientSecret,
                filtre,
                sayfalama,
                varyasyonAyar);

            if (result is null || result.Count == 0)
                return new TicimaxGetProductResult(false, $"Barkod ile eşleşen ürün bulunamadı: {barcode}", null);

            var varyasyon = result[0];
            var productDetail = MapToProductDetail(varyasyon);

            return new TicimaxGetProductResult(true, "Ürün başarıyla getirildi.", productDetail);
        }
        catch (Exception ex)
        {
            return new TicimaxGetProductResult(false, $"Ticimax ürün sorgulama hatası: {ex.Message}", null);
        }
    }

    /// <summary>
    /// IntegrationProperties'den Ticimax bağlantı bilgilerini alır.
    /// </summary>
    private async Task<TicimaxProductConnectionInfo?> GetConnectionInfoAsync(Guid companyId, Guid integrationUserId)
    {
        var properties = await _integrationPropertyRepository
            .GetWhere(p => p.CompanyId == companyId
                && p.IntegrationUserId == integrationUserId
                && !p.IsBlocked, tracking: false)
            .ToListAsync();

        var clientSecret = properties.FirstOrDefault(p => p.Key == KeyWebServisKodu)?.Value;
        var baseUrl = properties.FirstOrDefault(p => p.Key == KeyAlanAdi)?.Value;

        if (string.IsNullOrWhiteSpace(clientSecret) || string.IsNullOrWhiteSpace(baseUrl))
            return null;

        return new TicimaxProductConnectionInfo(baseUrl, clientSecret);
    }

    /// <summary>
    /// Ticimax Varyasyon nesnesini DTO'ya dönüştürür.
    /// </summary>
    private static TicimaxProductDetail MapToProductDetail(Varyasyon v)
    {
        return new TicimaxProductDetail(
            Barkod: v.Barkod,
            StokKodu: v.StokKodu,
            SatisFiyati: v.SatisFiyati,
            IndirimliFiyati: v.IndirimliFiyati,
            StokAdedi: v.StokAdedi);
    }

    /// <summary>
    /// Ticimax ürün servisi SOAP client'ı oluşturur.
    /// </summary>
    private static UrunServisClient CreateClient(string baseUrl)
    {
        const string addressFormat = "https://{0}/Servis/UrunServis.svc";

        var binding = new BasicHttpBinding(BasicHttpSecurityMode.Transport)
        {
            Security =
            {
                Transport = new HttpTransportSecurity
                {
                    ClientCredentialType = HttpClientCredentialType.None
                }
            },
            MaxReceivedMessageSize = 104857600,
            OpenTimeout = TimeSpan.FromMinutes(2),
            CloseTimeout = TimeSpan.FromMinutes(2),
            SendTimeout = TimeSpan.FromMinutes(2),
            ReceiveTimeout = TimeSpan.FromMinutes(2)
        };

        var endpointAddress = new EndpointAddress(new Uri(string.Format(addressFormat, baseUrl)));
        return new UrunServisClient(binding, endpointAddress);
    }
}

/// <summary>
/// IntegrationProperties'den alınan Ticimax bağlantı bilgileri (Product servisi için).
/// </summary>
internal record TicimaxProductConnectionInfo(
    string BaseUrl,
    string ClientSecret);