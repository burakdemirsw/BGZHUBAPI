using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Hepsiburada sipariş, katalog ürün ve listing (stok) operasyonları.
/// </summary>
public class HepsiburadaService : IHepsiburadaService
{
    private const string ProviderCode = "hepsiburada";
    private const string DefaultOrderBaseUrl = "https://mpop.hepsiburada.com";
    private const string DefaultCatalogBaseUrl = "https://mpop.hepsiburada.com";
    private const string DefaultListingBaseUrl = "https://listing-external.hepsiburada.com";
    private const string DefaultOmsBaseUrl = "https://oms-external.hepsiburada.com";
    private const int MaxProductPageSize = 100;
    private const int MaxListingLimit = 100;
    private const int MaxOrderListLimit = 100;
    private const int MaxStockUploadItemCount = 4000;
    // Barkoddan SKU çözümü satır başına bir katalog çağrısı yaptığı için sınırlandırılır.
    private const int MaxBarcodeResolveCount = 100;
    private const string HepsiburadaSkuPrefix = "HB";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Barkoddan çözülemeyen hepsiburadaSku gövdeye null olarak yazılmasın diye boş alanlar atlanır.
    private static readonly JsonSerializerOptions RequestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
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
    public Task<HepsiburadaOrderListResponse?> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.OrderNumber) && string.IsNullOrWhiteSpace(query.PackageNumber))
            throw AppErrors.HepsiburadaInvalidRequest("orderNumber veya packageNumber zorunludur.");

        var queryParams = new List<string>();
        AddIfNotEmpty(queryParams, "orderNumber", query.OrderNumber);
        AddIfNotEmpty(queryParams, "packageNumber", query.PackageNumber);

        return RunWithLogContextAsync(companyId, "hepsiburada_get_orders", () =>
            SendRequestAsync<HepsiburadaOrderListResponse>(
                companyId,
                HepsiburadaApi.Order,
                sellerId => $"/order/merchantid/{Uri.EscapeDataString(sellerId)}?{string.Join("&", queryParams)}",
                body: null,
                cancellationToken));
    }

    /// <summary>
    /// Hepsiburada OMS siparişlerini tarih aralığı ve offset/limit ile listeler. Hepsiburada 24 saatten geniş aralıkta
    /// enddate'i yok sayıp begindate + 24 saat uygular; daha geniş aralık için çağrı günlere bölünmelidir.
    /// </summary>
    public Task<HepsiburadaOrderPageResponse?> GetOrderListAsync(Guid companyId, HepsiburadaOrderListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Offset < 0)
            throw AppErrors.HepsiburadaInvalidRequest("offset 0'dan küçük olamaz.");

        if (query.Limit is < 1 or > MaxOrderListLimit)
            throw AppErrors.HepsiburadaInvalidRequest($"limit 1 ile {MaxOrderListLimit} arasında olmalıdır.");

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.HepsiburadaInvalidRequest("startDate, endDate değerinden büyük olamaz.");

        var queryParams = new List<string> { $"offset={query.Offset}", $"limit={query.Limit}" };
        AddIfNotEmpty(queryParams, "begindate", FormatOmsDate(query.StartDate));
        AddIfNotEmpty(queryParams, "enddate", FormatOmsDate(query.EndDate));

        return RunWithLogContextAsync(companyId, "hepsiburada_get_order_list", () =>
            SendRequestAsync<HepsiburadaOrderPageResponse>(
                companyId,
                HepsiburadaApi.Oms,
                sellerId => $"/orders/merchantid/{Uri.EscapeDataString(sellerId)}?{string.Join("&", queryParams)}",
                body: null,
                cancellationToken));
    }

    /// <summary>
    /// Hepsiburada katalog ürünlerini barkod / satıcı SKU / Hepsiburada SKU filtresiyle listeler.
    /// </summary>
    public Task<HepsiburadaCatalogProductResponse?> GetProductsAsync(Guid companyId, HepsiburadaProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 0)
            throw AppErrors.HepsiburadaInvalidRequest("page 0'dan küçük olamaz.");

        if (query.Size is < 1 or > MaxProductPageSize)
            throw AppErrors.HepsiburadaInvalidRequest($"size 1 ile {MaxProductPageSize} arasında olmalıdır.");

        return RunWithLogContextAsync(companyId, "hepsiburada_get_products", () =>
            GetCatalogProductsCoreAsync(companyId, query, cancellationToken));
    }

    /// <summary>
    /// Hepsiburada listing'lerini (stok, fiyat, satış durumu) SKU listeleriyle çeker.
    /// </summary>
    public Task<HepsiburadaListingResponse?> GetListingsAsync(Guid companyId, HepsiburadaListingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Offset < 0)
            throw AppErrors.HepsiburadaInvalidRequest("offset 0'dan küçük olamaz.");

        if (query.Limit is < 1 or > MaxListingLimit)
            throw AppErrors.HepsiburadaInvalidRequest($"limit 1 ile {MaxListingLimit} arasında olmalıdır.");

        return RunWithLogContextAsync(companyId, "hepsiburada_get_listings", () =>
            GetListingsCoreAsync(companyId, query, cancellationToken));
    }

    /// <summary>
    /// Barkod veya ürün kodu ile ürünün stok ve fiyat bilgisini çeker.
    /// </summary>
    public Task<HepsiburadaProductStockResponse> GetProductStockAsync(Guid companyId, HepsiburadaProductStockQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var barcode = query.Barcode?.Trim();
        var productCode = query.ProductCode?.Trim();

        if (string.IsNullOrEmpty(barcode) && string.IsNullOrEmpty(productCode))
            throw AppErrors.HepsiburadaStockFilterRequired;

        return RunWithLogContextAsync(companyId, "hepsiburada_get_product_stock", async () =>
        {
            // Listing API barkod filtresi sunmadığı için barkod önce katalogda satıcı SKU'ya çevrilir.
            var catalogFilter = !string.IsNullOrEmpty(barcode)
                ? new HepsiburadaProductQuery(Barcode: barcode, Size: MaxProductPageSize)
                : IsHepsiburadaSku(productCode!)
                    ? new HepsiburadaProductQuery(HepsiburadaSku: productCode, Size: MaxProductPageSize)
                    : new HepsiburadaProductQuery(MerchantSku: productCode, Size: MaxProductPageSize);

            var catalogProducts = (await GetCatalogProductsCoreAsync(companyId, catalogFilter, cancellationToken))?.Data ?? [];

            var listingQuery = BuildStockListingQuery(barcode, productCode, catalogProducts);
            if (listingQuery is null)
                return new HepsiburadaProductStockResponse(barcode, productCode, 0, []);

            var listings = (await GetListingsCoreAsync(companyId, listingQuery, cancellationToken))?.Listings ?? [];
            var items = listings.Select(listing => MapToStockItem(listing, catalogProducts)).ToList();

            return new HepsiburadaProductStockResponse(barcode, productCode, items.Sum(item => item.AvailableStock), items);
        });
    }

    /// <summary>
    /// Barkod veya satıcı SKU bazlı stok güncellemesini Hepsiburada'ya gönderir; sonuç dönen Id ile asenkron sorgulanır.
    /// </summary>
    public Task<HepsiburadaUploadResponse?> UpdateStockAsync(Guid companyId, HepsiburadaStockUpdateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateStockUpdateRequest(request);

        return RunWithLogContextAsync(companyId, "hepsiburada_update_stock", async () =>
        {
            var body = new List<object>(request.Items.Count);

            foreach (var item in request.Items)
            {
                var (merchantSku, hepsiburadaSku) = await ResolveSkuAsync(companyId, item, cancellationToken);
                body.Add(new { merchantSku, hepsiburadaSku, availableStock = item.AvailableStock });
            }

            return await SendRequestAsync<HepsiburadaUploadResponse>(
                companyId,
                HepsiburadaApi.Listing,
                sellerId => $"/listings/merchantid/{Uri.EscapeDataString(sellerId)}/stock-uploads",
                body,
                cancellationToken);
        });
    }

    /// <summary>
    /// Stok güncellemesinin işlenme sonucunu çeker.
    /// </summary>
    public Task<HepsiburadaUploadResultResponse?> GetStockUploadResultAsync(Guid companyId, string uploadId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(uploadId))
            throw AppErrors.HepsiburadaUploadIdRequired;

        return RunWithLogContextAsync(companyId, "hepsiburada_get_stock_upload_result", () =>
            SendRequestAsync<HepsiburadaUploadResultResponse>(
                companyId,
                HepsiburadaApi.Listing,
                sellerId => $"/listings/merchantid/{Uri.EscapeDataString(sellerId)}/stock-uploads/id/{Uri.EscapeDataString(uploadId.Trim())}",
                body: null,
                cancellationToken));
    }

    // ══════════════════════════════════════════════════════════════
    // Ortak istek altyapısı
    // ══════════════════════════════════════════════════════════════

    private enum HepsiburadaApi
    {
        Order,
        Oms,
        Catalog,
        Listing
    }

    /// <summary>
    /// Router dışından (ör. controller) gelen çağrılarda da tüm isteklerin doğru tool adıyla loglanmasını sağlar.
    /// </summary>
    private async Task<T> RunWithLogContextAsync<T>(Guid companyId, string toolName, Func<Task<T>> action)
    {
        var isLocalContext = false;
        if (_contextAccessor.Current == null)
        {
            _contextAccessor.Set(companyId, ProviderCode, toolName);
            isLocalContext = true;
        }

        try
        {
            return await action();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsiburada isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            throw;
        }
        finally
        {
            if (isLocalContext)
            {
                _contextAccessor.Clear();
            }
        }
    }

    /// <summary>
    /// Credential alma, HTTP yetkilendirme ve istek gönderme adımlarını tek noktada birleştirir.
    /// Body verilirse POST, verilmezse GET atılır.
    /// </summary>
    private async Task<T?> SendRequestAsync<T>(
        Guid companyId,
        HepsiburadaApi api,
        Func<string, string> pathBuilder,
        object? body,
        CancellationToken cancellationToken)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var sellerId = credentials.Require("seller_id");
        var apiKey = credentials.Require("api_key");
        var userAgent = credentials.Require("user_agent");

        // Test (SIT) ortamında çalışabilmek için base URL'ler credential ile ezilebilir.
        var baseUrl = api switch
        {
            HepsiburadaApi.Catalog => credentials.Get("catalog_base_url") ?? DefaultCatalogBaseUrl,
            HepsiburadaApi.Listing => credentials.Get("listing_base_url") ?? DefaultListingBaseUrl,
            HepsiburadaApi.Oms => credentials.Get("oms_base_url") ?? DefaultOmsBaseUrl,
            _ => credentials.Get("order_base_url") ?? DefaultOrderBaseUrl
        };

        using var client = _httpClientFactory.CreateClient("extension-http-logger");
        var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{sellerId}:{apiKey}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        var endpoint = $"{baseUrl.TrimEnd('/')}{pathBuilder(sellerId)}";
        using var response = body is null
            ? await client.GetAsync(endpoint, cancellationToken)
            : await client.PostAsJsonAsync(endpoint, body, RequestJsonOptions, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw AppErrors.HepsiburadaApiError($"Hepsiburada API hata: {(int)response.StatusCode} - {content}");

        return string.IsNullOrWhiteSpace(content) ? default : JsonSerializer.Deserialize<T>(content, JsonOptions);
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün / stok yardımcıları
    // ══════════════════════════════════════════════════════════════

    private async Task<HepsiburadaCatalogProductResponse?> GetCatalogProductsCoreAsync(Guid companyId, HepsiburadaProductQuery query, CancellationToken cancellationToken)
    {
        var queryParams = new List<string> { $"page={query.Page}", $"size={query.Size}" };
        AddIfNotEmpty(queryParams, "barcode", query.Barcode);
        AddIfNotEmpty(queryParams, "merchantSku", query.MerchantSku);
        AddIfNotEmpty(queryParams, "hbSku", query.HepsiburadaSku);

        var response = await SendRequestAsync<HepsiburadaCatalogProductResponse>(
            companyId,
            HepsiburadaApi.Catalog,
            sellerId => $"/product/api/products/all-products-of-merchant/{Uri.EscapeDataString(sellerId)}?{string.Join("&", queryParams)}",
            body: null,
            cancellationToken);

        // Katalog filtresi yok sayılırsa tüm ürünler döneceği için sonuç istemci tarafında da daraltılır.
        response?.Data.RemoveAll(product =>
            !Matches(product.Barcode, query.Barcode)
            || !Matches(product.MerchantSku, query.MerchantSku)
            || !Matches(product.HepsiburadaSku, query.HepsiburadaSku));

        return response;
    }

    private Task<HepsiburadaListingResponse?> GetListingsCoreAsync(Guid companyId, HepsiburadaListingQuery query, CancellationToken cancellationToken)
    {
        var queryParams = new List<string> { $"offset={query.Offset}", $"limit={query.Limit}" };
        AddIfNotEmpty(queryParams, "merchantSkuList", JoinSkus(query.MerchantSkus));
        AddIfNotEmpty(queryParams, "hbSkuList", JoinSkus(query.HepsiburadaSkus));

        return SendRequestAsync<HepsiburadaListingResponse>(
            companyId,
            HepsiburadaApi.Listing,
            sellerId => $"/listings/merchantid/{Uri.EscapeDataString(sellerId)}?{string.Join("&", queryParams)}",
            body: null,
            cancellationToken);
    }

    /// <summary>
    /// Katalogda karşılığı bulunamayan ürün kodu yine de listing'de aranır; ürün kataloğa henüz düşmemiş olabilir.
    /// Barkod için ise katalog dışında SKU'ya ulaşmanın yolu olmadığından sonuç boş döner.
    /// </summary>
    private static HepsiburadaListingQuery? BuildStockListingQuery(string? barcode, string? productCode, List<HepsiburadaCatalogProduct> catalogProducts)
    {
        var merchantSkus = catalogProducts
            .Select(product => product.MerchantSku)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxListingLimit)
            .ToList();

        if (merchantSkus.Count > 0)
            return new HepsiburadaListingQuery(MerchantSkus: merchantSkus, Limit: MaxListingLimit);

        if (!string.IsNullOrEmpty(barcode))
            return null;

        return IsHepsiburadaSku(productCode!)
            ? new HepsiburadaListingQuery(HepsiburadaSkus: [productCode!], Limit: MaxListingLimit)
            : new HepsiburadaListingQuery(MerchantSkus: [productCode!], Limit: MaxListingLimit);
    }

    private async Task<(string MerchantSku, string? HepsiburadaSku)> ResolveSkuAsync(Guid companyId, HepsiburadaStockUpdateItem item, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(item.MerchantSku))
            return (item.MerchantSku.Trim(), null);

        var barcode = item.Barcode!.Trim();
        var products = (await GetCatalogProductsCoreAsync(companyId, new HepsiburadaProductQuery(Barcode: barcode, Size: MaxProductPageSize), cancellationToken))?.Data ?? [];
        var product = products.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.MerchantSku))
            ?? throw AppErrors.HepsiburadaInvalidRequest($"{barcode} barkoduna ait ürün Hepsiburada kataloğunda bulunamadı.");

        return (product.MerchantSku!, product.HepsiburadaSku);
    }

    private static HepsiburadaProductStockItem MapToStockItem(HepsiburadaListing listing, List<HepsiburadaCatalogProduct> catalogProducts)
    {
        var catalogProduct = catalogProducts.FirstOrDefault(product =>
            string.Equals(product.MerchantSku, listing.MerchantSku, StringComparison.OrdinalIgnoreCase));

        return new HepsiburadaProductStockItem(
            catalogProduct?.Barcode,
            listing.MerchantSku,
            listing.HepsiburadaSku ?? catalogProduct?.HepsiburadaSku,
            catalogProduct?.ProductName,
            listing.AvailableStock ?? 0,
            listing.Price,
            listing.DispatchTime,
            listing.IsSalable ?? false,
            listing.IsLocked ?? false);
    }

    private static void ValidateStockUpdateRequest(HepsiburadaStockUpdateRequest request)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw AppErrors.HepsiburadaUpdateItemsRequired;

        if (request.Items.Count > MaxStockUploadItemCount)
            throw AppErrors.HepsiburadaInvalidRequest($"items en fazla {MaxStockUploadItemCount} adet olabilir.");

        foreach (var item in request.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Barcode) && string.IsNullOrWhiteSpace(item.MerchantSku))
                throw AppErrors.HepsiburadaInvalidRequest("Her satırda barcode veya merchantSku zorunludur.");

            if (item.AvailableStock < 0)
                throw AppErrors.HepsiburadaInvalidRequest($"{item.MerchantSku ?? item.Barcode} için availableStock negatif olamaz.");
        }

        var barcodeResolveCount = request.Items.Count(item => string.IsNullOrWhiteSpace(item.MerchantSku));
        if (barcodeResolveCount > MaxBarcodeResolveCount)
            throw AppErrors.HepsiburadaInvalidRequest($"Sadece barkod ile en fazla {MaxBarcodeResolveCount} satır güncellenebilir; daha fazlası için merchantSku gönderin.");

        var duplicateKey = request.Items
            .GroupBy(item => (item.MerchantSku ?? item.Barcode)!.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1)?.Key;

        if (duplicateKey is not null)
            throw AppErrors.HepsiburadaInvalidRequest($"{duplicateKey} istekte birden fazla kez geçiyor.");
    }

    private static bool IsHepsiburadaSku(string code) =>
        code.StartsWith(HepsiburadaSkuPrefix, StringComparison.OrdinalIgnoreCase);

    private static bool Matches(string? actual, string? expected) =>
        string.IsNullOrWhiteSpace(expected) || string.Equals(actual?.Trim(), expected.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string? JoinSkus(IReadOnlyList<string>? skus) =>
        skus is null ? null : string.Join(",", skus.Where(sku => !string.IsNullOrWhiteSpace(sku)).Select(sku => sku.Trim()));

    private static void AddIfNotEmpty(List<string> parts, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parts.Add($"{key}={Uri.EscapeDataString(value.Trim())}");
    }

    // OMS tarih filtreleri "yyyy-MM-dd HH:mm" biçimini bekler.
    private static string? FormatOmsDate(DateTime? value) =>
        value?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
