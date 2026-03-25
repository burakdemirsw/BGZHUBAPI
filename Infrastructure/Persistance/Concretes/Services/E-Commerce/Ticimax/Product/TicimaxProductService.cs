using Application.DTOs.ImageSearch;
using Application.Repositories;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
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
    private readonly IIntegrationConnectionRepository _integrationConnectionRepository;
    private readonly IXmlFeedService _xmlFeedService;
    private readonly ILogger<TicimaxProductIntegrationService> _logger;

    private const string KeyWebServisKodu = "Web_Servis_Kodu";
    private const string KeyAlanAdi = "Alan_Adı";
    private const string TicimaxXmlFeedConnectionName = "Ticimax XML Feed";

    public TicimaxProductIntegrationService(
        IIntegrationPropertyRepository integrationPropertyRepository,
        IIntegrationConnectionRepository integrationConnectionRepository,
        IXmlFeedService xmlFeedService,
        ILogger<TicimaxProductIntegrationService> logger)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
        _integrationConnectionRepository = integrationConnectionRepository;
        _xmlFeedService = xmlFeedService;
        _logger = logger;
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

    /// <inheritdoc/>
    public async Task<ProductSearchResult> SearchProductsFromXmlAsync(
        Guid integrationUserId,
        ProductSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            // 1. IntegrationConnections'dan Ticimax XML Feed URL'ini al
            var xmlConnection = await _integrationConnectionRepository
                .GetWhere(
                    c => c.IntegrationUserId == integrationUserId
                         && c.Name == TicimaxXmlFeedConnectionName
                         && !c.IsBlocked,
                    tracking: false)
                .FirstOrDefaultAsync();

            if (xmlConnection is null || string.IsNullOrWhiteSpace(xmlConnection.Url))
            {
                return new ProductSearchResult(false, "Ticimax XML Feed bağlantısı bulunamadı.", null);
            }

            var feedUrl = xmlConnection.Url;
            _logger.LogInformation(
                "Ticimax XML ürün araması başlatılıyor: IntegrationUserId={IntegrationUserId}, FeedUrl={FeedUrl}",
                integrationUserId, feedUrl);

            // 2. XML feed'i parse et
            var feedProducts = (await _xmlFeedService.ParseFeedAsync(
                feedUrl, request.CompanyId, integrationUserId)).ToList();

            if (feedProducts.Count == 0)
            {
                return new ProductSearchResult(true, null, []);
            }

            // 3. Kriterlere göre filtrele
            IEnumerable<XmlProductDto> filtered = feedProducts;

            if (!string.IsNullOrWhiteSpace(request.ItemCode))
                filtered = filtered.Where(p => string.Equals(p.ItemCode, request.ItemCode, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(request.Barcode))
                filtered = filtered.Where(p => string.Equals(p.Barcode, request.Barcode, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(request.Name))
            {
                var nameTerm = request.Name.ToLowerInvariant();
                filtered = filtered.Where(p => p.Name != null && p.Name.ToLowerInvariant().Contains(nameTerm));
            }

            if (!string.IsNullOrWhiteSpace(request.Color))
            {
                var colorTerm = request.Color.ToLowerInvariant();
                filtered = filtered.Where(p =>
                    (p.Color != null && p.Color.ToLowerInvariant().Contains(colorTerm)));
            }

            if (!string.IsNullOrWhiteSpace(request.Size))
                filtered = filtered.Where(p => string.Equals(p.Size, request.Size, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(request.Category))
            {
                var categoryTerm = request.Category.ToLowerInvariant();
                filtered = filtered.Where(p => p.Category != null && p.Category.ToLowerInvariant().Contains(categoryTerm));
            }

            if (!string.IsNullOrWhiteSpace(request.ProductUrl))
            {
                var urlTerm = request.ProductUrl.ToLowerInvariant();
                filtered = filtered.Where(p => p.ProductUrl != null && p.ProductUrl.ToLowerInvariant().Contains(urlTerm));
            }

            // 4. MaxResults kadar al ve ProductSearchItem'a dönüştür
            var products = filtered
                .Take(request.MaxResults)
                .Select(p => new ProductSearchItem(
                    Id: Guid.Empty,
                    ProductCode: p.ProductCode,
                    Name: p.Name,
                    ItemCode: p.ItemCode,
                    Barcode: p.Barcode,
                    Brand: p.Brand,
                    Category: p.Category,
                    Color: p.Color,
                    Size: p.Size,
                    Price: p.Price,
                    SalePrice: p.SalePrice,
                    Currency: p.Currency,
                    Availability: p.Availability,
                    ImageUrl: p.ImageUrl,
                    ProductUrl: p.ProductUrl,
                    Stock: p.Stock,
                    AdditionalImages: p.AdditionalImages))
                .ToList();

            _logger.LogInformation(
                "Ticimax XML ürün araması tamamlandı: IntegrationUserId={IntegrationUserId}, Feed={FeedCount}, Sonuç={ResultCount}",
                integrationUserId, feedProducts.Count, products.Count);

            return new ProductSearchResult(true, null, products);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ticimax XML ürün arama hatası: IntegrationUserId={IntegrationUserId}", integrationUserId);
            return new ProductSearchResult(false, $"XML ürün arama hatası: {ex.Message}", null);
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