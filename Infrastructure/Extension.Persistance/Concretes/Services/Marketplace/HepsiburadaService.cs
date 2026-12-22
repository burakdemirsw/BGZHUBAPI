using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;

using Extension.Persistance.Concretes.Services.Marketplace.RateLimit;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// Hepsiburada sipariş, katalog ürün, listing (stok) ve Satıcıya Sor (müşteri sorusu) operasyonları.
/// Okuma çağrılarının yanında soru cevaplama gibi yazma çağrısını da kapsar.
/// </summary>
public class HepsiburadaService : IHepsiburadaService
{
    private const string ProviderCode = "hepsiburada";
    private const string DefaultOrderBaseUrl = "https://mpop.hepsiburada.com";
    private const string DefaultCatalogBaseUrl = "https://mpop.hepsiburada.com";
    private const string DefaultListingBaseUrl = "https://listing-external.hepsiburada.com";
    private const string DefaultOmsBaseUrl = "https://oms-external.hepsiburada.com";
    private const string DefaultAskToSellerBaseUrl = "https://api-asktoseller-merchant.hepsiburada.com";
    private const string AskToSellerApiPrefix = "/api/v1.0";
    private const int MaxProductPageSize = 100;
    private const int MaxListingLimit = 100;
    private const int MaxOrderListLimit = 100;
    private const int MaxStockUploadItemCount = 4000;
    // Barkoddan SKU çözümü satır başına bir katalog çağrısı yaptığı için sınırlandırılır.
    private const int MaxBarcodeResolveCount = 100;
    // Hepsiburada Satıcıya Sor için üst sınır belgelemez; LLM'in tek çağrıda aşırı veri çekmesini önlemek için sınırlandırılır.
    private const int MaxQuestionPageSize = 100;
    private const int MaxQuestionAnswerLength = 2000;
    private const string HepsiburadaSkuPrefix = "HB";
    private const string CustomersToolName = "hepsiburada_get_customers";
    private const string CustomerQuestionsToolName = "hepsiburada_get_customer_questions";
    private const string AnswerCustomerQuestionToolName = "hepsiburada_answer_customer_question";
    private const string CustomerQuestionCountsToolName = "hepsiburada_get_customer_question_counts";
    private const string EmptySuccessJson = """{"success":true}""";

    // OMS sipariş listesi tek istekte en fazla 24 saatlik aralık kabul eder; varsayılan tarama 3 gündür.
    private static readonly TimeSpan MaxOmsOrderWindow = TimeSpan.FromHours(24);
    private static readonly TimeSpan DefaultCustomerScanRange = TimeSpan.FromDays(3);
    private const int MaxCustomerScanRequests = 40;

    // Ürün taraması 31 günlük aralıkta gün başına birkaç OMS sayfasına izin verir; üstü kesilir ve işaretlenir.
    private static readonly TimeSpan MaxProductDateRange = TimeSpan.FromDays(31);
    private const int MaxProductScanRequests = 150;
    // Barkod / SKU filtresi birkaç kayıt döner; filtre yok sayılırsa tüm kataloğu çekmemek için sayfa sınırı.
    private const int MaxCatalogFilterPages = 5;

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
    /// Barkoda ait katalog ürünlerini çeker.
    /// </summary>
    public Task<IReadOnlyList<HepsiburadaCatalogProduct>> GetProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            throw AppErrors.HepsiburadaInvalidRequest("barcode zorunludur.");

        return RunWithLogContextAsync(companyId, "hepsiburada_get_products_by_barcode", () =>
            GetAllCatalogProductsAsync(companyId, new HepsiburadaProductQuery(Barcode: barcode.Trim(), Size: MaxProductPageSize), cancellationToken));
    }

    /// <summary>
    /// Ürün koduna ait katalog ürünlerini çeker; "HB" ile başlayan kod Hepsiburada SKU, diğerleri satıcı SKU sayılır.
    /// </summary>
    public Task<IReadOnlyList<HepsiburadaCatalogProduct>> GetProductsByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productCode))
            throw AppErrors.HepsiburadaInvalidRequest("productCode zorunludur.");

        return RunWithLogContextAsync(companyId, "hepsiburada_get_products_by_product_code", () =>
            GetAllCatalogProductsAsync(companyId, BuildProductCodeQuery(productCode.Trim()), cancellationToken));
    }

    /// <summary>
    /// Hepsiburada katalog API'si tarih filtresi sunmadığından aralıktaki OMS siparişleri 24 saatlik pencerelerle
    /// taranır; sipariş alan farklı ürünler (satıcı SKU) bulunur ve yalnızca istenen sayfadaki ürünler için katalog
    /// sorgulanır. Katalogda bulunamayan ürün sipariş satırındaki bilgiyle döner.
    /// </summary>
    public Task<HepsiburadaProductDateRangeResponse> GetProductsByDateRangeAsync(Guid companyId, HepsiburadaProductDateRangeQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate >= query.EndDate)
            throw AppErrors.HepsiburadaInvalidRequest("startDate, endDate değerinden küçük olmalıdır.");

        if (query.EndDate - query.StartDate > MaxProductDateRange)
            throw AppErrors.HepsiburadaInvalidRequest($"Tarih aralığı en fazla {MaxProductDateRange.TotalDays:0} gün olabilir.");

        if (query.Page < 0)
            throw AppErrors.HepsiburadaInvalidRequest("page 0'dan küçük olamaz.");

        if (query.Size is < 1 or > MaxProductPageSize)
            throw AppErrors.HepsiburadaInvalidRequest($"size 1 ile {MaxProductPageSize} arasında olmalıdır.");

        return RunWithLogContextAsync(companyId, "hepsiburada_get_products_by_date_range", async () =>
        {
            var (orderItems, isTruncated) = await ScanOrderedProductsAsync(companyId, query.StartDate, query.EndDate, cancellationToken);
            var pageItems = orderItems.Skip(query.Page * query.Size).Take(query.Size).ToList();

            var products = new List<HepsiburadaCatalogProduct>(pageItems.Count);
            foreach (var orderItem in pageItems)
            {
                var catalogQuery = !string.IsNullOrWhiteSpace(orderItem.MerchantSku)
                    ? new HepsiburadaProductQuery(MerchantSku: orderItem.MerchantSku.Trim(), Size: MaxProductPageSize)
                    : new HepsiburadaProductQuery(Barcode: ResolveOrderItemBarcode(orderItem), Size: MaxProductPageSize);

                var catalogProducts = (await GetCatalogProductsCoreAsync(companyId, catalogQuery, cancellationToken))?.Data ?? [];
                products.AddRange(catalogProducts.Count > 0 ? catalogProducts : [MapOrderItemToProduct(orderItem)]);
            }

            var hasMore = (query.Page + 1) * query.Size < orderItems.Count;
            return new HepsiburadaProductDateRangeResponse(query.StartDate, query.EndDate, orderItems.Count, query.Page, query.Size, hasMore, isTruncated, products);
        });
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
                : BuildProductCodeQuery(productCode!);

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
    // Satıcıya Sor (müşteri soruları)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Satıcıya sorulan müşteri sorularını GET /api/v1.0/issues ile listeler. Cevap bekleyen sorular status=1 (WaitingForAnswer);
    /// birden fazla durum verilirse her biri ayrı status parametresi olarak gönderilir.
    /// </summary>
    public Task<MarketplaceToolResult> GetCustomerQuestionsAsync(Guid companyId, HepsiburadaQuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (statuses, sortBy, validationError) = ValidateQuestionQuery(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, CustomerQuestionsToolName, validationError));

        return ExecuteAskToSellerAsync(companyId, CustomerQuestionsToolName, HttpMethod.Get, BuildQuestionsPath(query, statuses, sortBy), content: null, TryResolveQuestionCount, cancellationToken);
    }

    /// <summary>
    /// Cevap bekleyen bir müşteri sorusunu POST /api/v1.0/issues/{number}/answer ile cevaplar. Süresi (expireDate) dolmuş
    /// sorular için Hepsiburada hata döner ve soru AutoClosed durumuna geçer.
    /// </summary>
    public Task<MarketplaceToolResult> AnswerCustomerQuestionAsync(Guid companyId, HepsiburadaAnswerQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidateAnswerRequest(request);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, AnswerCustomerQuestionToolName, validationError));

        var path = $"/issues/{request.IssueNumber!.Value}/answer";
        return ExecuteAskToSellerAsync(companyId, AnswerCustomerQuestionToolName, HttpMethod.Post, path, BuildAnswerContent(request), _ => 1, cancellationToken);
    }

    /// <summary>
    /// Satıcıya sorulan soruların durum bazlı sayılarını GET /api/v1.0/issues/count ile çeker.
    /// </summary>
    public Task<MarketplaceToolResult> GetCustomerQuestionCountsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ExecuteAskToSellerAsync(companyId, CustomerQuestionCountsToolName, HttpMethod.Get, "/issues/count", content: null, _ => null, cancellationToken);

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
    /// <summary>
    /// Hepsiburada'da müşteri listeleme API'si olmadığından OMS siparişleri 24 saatlik pencerelerle taranır ve
    /// müşteri ID, e-posta, ad veya telefon ile eşleşen satırlar sipariş numarasına göre profil olarak gruplanır.
    /// </summary>
    public Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, HepsiburadaCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!MarketplaceCustomerAggregator.HasAnyFilter(query.CustomerId, query.Email, query.Name, query.Phone))
            throw AppErrors.MarketplaceCustomerFilterRequired;

        var (startDate, endDate) = MarketplaceCustomerAggregator.ResolveDateRange(query.StartDate, query.EndDate, DefaultCustomerScanRange);
        var maxRequests = MarketplaceCustomerAggregator.ClampMaxRequests(query.MaxRequests, MaxCustomerScanRequests);

        return RunWithLogContextAsync(companyId, CustomersToolName, () =>
            MarketplaceCustomerAggregator.ScanAsync(
                ProviderCode,
                startDate,
                endDate,
                MaxOmsOrderWindow,
                maxRequests,
                query.CustomerId,
                query.Email,
                query.Name,
                query.Phone,
                async (windowStart, windowEnd, page, ct) =>
                {
                    var offset = page * MaxOrderListLimit;
                    var queryParams = new List<string> { $"offset={offset}", $"limit={MaxOrderListLimit}" };
                    AddIfNotEmpty(queryParams, "begindate", FormatOmsDate(windowStart));
                    AddIfNotEmpty(queryParams, "enddate", FormatOmsDate(windowEnd));

                    var response = await SendRequestAsync<HepsiburadaOrderPageResponse>(
                        companyId,
                        HepsiburadaApi.Oms,
                        sellerId => $"/orders/merchantid/{Uri.EscapeDataString(sellerId)}?{string.Join("&", queryParams)}",
                        body: null,
                        ct);

                    var items = response?.Items ?? [];
                    var hasNextPage = items.Count >= MaxOrderListLimit && offset + items.Count < (response?.TotalCount ?? 0);

                    return new MarketplaceCustomerPageResult(items.Select(ToCustomerFact).ToList(), hasNextPage);
                },
                cancellationToken));
    }

    // OMS satır bazlı döner; aynı siparişin satırları aggregator'da sipariş numarasıyla birleşir, tutarlar toplanır.
    private static MarketplaceCustomerOrderFact ToCustomerFact(HepsiburadaOrderItem item)
    {
        var address = item.ShippingAddress;

        return new MarketplaceCustomerOrderFact(
            item.CustomerId,
            string.IsNullOrWhiteSpace(item.CustomerName) ? address?.Name : item.CustomerName,
            address?.Email,
            address?.PhoneNumber,
            item.OrderNumber,
            item.OrderDate,
            item.TotalPrice?.Amount,
            item.TotalPrice?.Currency,
            address is null
                ? null
                : new MarketplaceCustomerAddress(address.Name, address.Address, address.City, address.District ?? address.Town, address.PostalCode, address.PhoneNumber));
    }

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

        // Test (SIT) ortamında çalışabilmek için base URL'ler credential ile ezilebilir.
        var baseUrl = api switch
        {
            HepsiburadaApi.Catalog => credentials.Get("catalog_base_url") ?? DefaultCatalogBaseUrl,
            HepsiburadaApi.Listing => credentials.Get("listing_base_url") ?? DefaultListingBaseUrl,
            HepsiburadaApi.Oms => credentials.Get("oms_base_url") ?? DefaultOmsBaseUrl,
            _ => credentials.Get("order_base_url") ?? DefaultOrderBaseUrl
        };

        using var client = CreateAuthorizedClient(credentials, sellerId);

        var endpoint = $"{baseUrl.TrimEnd('/')}{pathBuilder(sellerId)}";
        using var response = body is null
            ? await client.GetAsync(endpoint, cancellationToken)
            : await client.PostAsJsonAsync(endpoint, body, RequestJsonOptions, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw AppErrors.HepsiburadaApiError(BuildApiErrorMessage(response.StatusCode, content));

        return string.IsNullOrWhiteSpace(content) ? default : JsonSerializer.Deserialize<T>(content, JsonOptions);
    }

    /// <summary>
    /// Satıcıya Sor API'si diğer Hepsiburada API'lerinden farklı olarak merchantId header'ı ister ve yanıt şeması
    /// belgelenmediğinden sonuç ham JSON olarak (MarketplaceToolResult) döner; hata durumunda exception yerine Fail üretilir.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteAskToSellerAsync(
        Guid companyId,
        string toolName,
        HttpMethod method,
        string path,
        HttpContent? content,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        try
        {
            return await RunWithLogContextAsync(companyId, toolName, async () =>
            {
                var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
                var sellerId = credentials.Require("seller_id");
                var baseUrl = credentials.Get("asktoseller_base_url") ?? DefaultAskToSellerBaseUrl;

                using var client = CreateAuthorizedClient(credentials, sellerId);
                client.DefaultRequestHeaders.Add("merchantId", sellerId);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                using var httpRequest = new HttpRequestMessage(method, $"{baseUrl.TrimEnd('/')}{AskToSellerApiPrefix}{path}") { Content = content };
                using var response = await client.SendAsync(httpRequest, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                    return MarketplaceToolResult.Fail(ProviderCode, toolName, BuildApiErrorMessage(response.StatusCode, body));

                var data = string.IsNullOrWhiteSpace(body) ? EmptySuccessJson : body;
                return MarketplaceToolResult.Ok(ProviderCode, toolName, data, countResolver(data));
            });
        }
        catch (Exception ex)
        {
            // RunWithLogContextAsync hatayı loglayıp yeniden fırlatır; tool sonucu sözleşmesi gereği burada Fail'e çevrilir.
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    /// <summary>
    /// Hata metnini kurar. Yetki hatasında Hepsiburada yalnız "Access Denied" yazar: ham JSON yerine kısa neden ve
    /// kontrol edilecek bilgiler yazılır ki bağlantı testi ekranında müşteri neyi düzelteceğini bilsin.
    /// </summary>
    private static string BuildApiErrorMessage(HttpStatusCode statusCode, string? body)
    {
        if (statusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden))
            return $"Hepsiburada API hata: {(int)statusCode} - {body}";

        var reason = ReadErrorMessage(body) ?? statusCode.ToString();
        return $"Hepsiburada bilgileri kabul etmedi ({(int)statusCode} {reason}). Satıcı (Merchant) ID, API anahtarı ve " +
               "User-Agent bilgisini kontrol edin; bilgiler doğruysa Hepsiburada'dan bu satıcı için entegrasyon yetkisi istenmelidir.";
    }

    private static string? ReadErrorMessage(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                   && document.RootElement.TryGetProperty("message", out var message)
                   && message.ValueKind == JsonValueKind.String
                   && !string.IsNullOrWhiteSpace(message.GetString())
                ? message.GetString()!.Trim()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private HttpClient CreateAuthorizedClient(MarketplaceCredentials credentials, string sellerId)
    {
        var apiKey = credentials.Require("api_key");
        var userAgent = credentials.Require("user_agent");

        var client = _httpClientFactory.CreateClient(MarketplaceRateLimitHandler.ClientName);
        var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{sellerId}:{apiKey}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        return client;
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

    /// <summary>
    /// Filtreye uyan tüm katalog sayfalarını toplar; tek barkod/SKU birkaç kayıt döndüğü için sayfa sınırı yalnızca korumadır.
    /// </summary>
    private async Task<IReadOnlyList<HepsiburadaCatalogProduct>> GetAllCatalogProductsAsync(Guid companyId, HepsiburadaProductQuery query, CancellationToken cancellationToken)
    {
        var products = new List<HepsiburadaCatalogProduct>();

        for (var page = 0; page < MaxCatalogFilterPages; page++)
        {
            var response = await GetCatalogProductsCoreAsync(companyId, query with { Page = page }, cancellationToken);
            products.AddRange(response?.Data ?? []);

            if (response is null || page + 1 >= (response.TotalPages ?? 0))
                break;
        }

        return products;
    }

    private static HepsiburadaProductQuery BuildProductCodeQuery(string productCode) =>
        IsHepsiburadaSku(productCode)
            ? new HepsiburadaProductQuery(HepsiburadaSku: productCode, Size: MaxProductPageSize)
            : new HepsiburadaProductQuery(MerchantSku: productCode, Size: MaxProductPageSize);

    /// <summary>
    /// Aralıktaki OMS sipariş satırlarını tarar ve ürün başına (satıcı SKU, yoksa barkod) ilk satırı döner.
    /// İstek sınırına takılırsa o ana kadar bulunan ürünler döner ve tarama kesik işaretlenir.
    /// </summary>
    private async Task<(List<HepsiburadaOrderItem> Items, bool IsTruncated)> ScanOrderedProductsAsync(
        Guid companyId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken)
    {
        var items = new List<HepsiburadaOrderItem>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var requestCount = 0;

        for (var windowStart = startDate; windowStart < endDate; windowStart += MaxOmsOrderWindow)
        {
            var windowEnd = windowStart + MaxOmsOrderWindow < endDate ? windowStart + MaxOmsOrderWindow : endDate;

            for (var offset = 0; ; offset += MaxOrderListLimit)
            {
                if (requestCount++ >= MaxProductScanRequests)
                    return (items, true);

                var queryParams = new List<string> { $"offset={offset}", $"limit={MaxOrderListLimit}" };
                AddIfNotEmpty(queryParams, "begindate", FormatOmsDate(windowStart));
                AddIfNotEmpty(queryParams, "enddate", FormatOmsDate(windowEnd));

                var response = await SendRequestAsync<HepsiburadaOrderPageResponse>(
                    companyId,
                    HepsiburadaApi.Oms,
                    sellerId => $"/orders/merchantid/{Uri.EscapeDataString(sellerId)}?{string.Join("&", queryParams)}",
                    body: null,
                    cancellationToken);

                var pageItems = response?.Items ?? [];
                foreach (var item in pageItems)
                {
                    var key = OrderedProductKey(item);
                    if (key is not null && seenKeys.Add(key))
                        items.Add(item);
                }

                if (pageItems.Count < MaxOrderListLimit || offset + pageItems.Count >= (response?.TotalCount ?? 0))
                    break;
            }
        }

        return (items, false);
    }

    private static string? OrderedProductKey(HepsiburadaOrderItem item)
    {
        var key = string.IsNullOrWhiteSpace(item.MerchantSku) ? ResolveOrderItemBarcode(item) : item.MerchantSku;
        return string.IsNullOrWhiteSpace(key) ? null : key.Trim();
    }

    private static string? ResolveOrderItemBarcode(HepsiburadaOrderItem item) =>
        string.IsNullOrWhiteSpace(item.ProductBarcode) ? item.Barcode?.Trim() : item.ProductBarcode.Trim();

    /// <summary>Kataloğa henüz düşmemiş (veya kaldırılmış) ürün sipariş satırındaki bilgiyle temsil edilir.</summary>
    private static HepsiburadaCatalogProduct MapOrderItemToProduct(HepsiburadaOrderItem item) => new()
    {
        MerchantSku = item.MerchantSku?.Trim(),
        Barcode = ResolveOrderItemBarcode(item),
        HepsiburadaSku = item.Sku?.Trim(),
        ProductName = item.Name,
        Tax = item.VatRate,
        Price = item.UnitPrice?.Amount,
        VariantTypeAttributes = item.Properties
            .Select(property => new HepsiburadaProductAttribute { Name = property.DisplayName ?? property.Name, Value = property.Value })
            .ToList()
    };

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

    // ══════════════════════════════════════════════════════════════
    // Satıcıya Sor yardımcıları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sorgu parametrelerini doğrular; status ve sortBy metinlerini Hepsiburada'nın beklediği sayısal değerlere çevirir.
    /// </summary>
    private static (List<int> Statuses, int? SortBy, string? Error) ValidateQuestionQuery(HepsiburadaQuestionQuery query)
    {
        if (query.Page < 1)
            return ([], null, "page 1'den küçük olamaz.");

        if (query.Size is < 1 or > MaxQuestionPageSize)
            return ([], null, $"size 1 ile {MaxQuestionPageSize} arasında olmalıdır.");

        if (query.Source is not null and not (1 or 2))
            return ([], null, "source 1 (siparişle ilgili değil) veya 2 (siparişle ilgili) olmalıdır.");

        if (query.IssueNumber is <= 0)
            return ([], null, "issueNumber 0'dan büyük olmalıdır.");

        if (query.MinCreatedAt > query.MaxCreatedAt)
            return ([], null, "minCreatedAt, maxCreatedAt değerinden büyük olamaz.");

        if (query.MinModifiedAt > query.MaxModifiedAt)
            return ([], null, "minModifiedAt, maxModifiedAt değerinden büyük olamaz.");

        if (!TryResolveEnumValue<HepsiburadaQuestionSortBy>(query.SortBy, out var sortBy))
            return ([], null, $"sortBy geçersiz. Geçerli değerler: {string.Join(", ", Enum.GetNames<HepsiburadaQuestionSortBy>())} veya 0-1 arası sayısal karşılığı.");

        // Birden fazla durum virgülle ayrılmış tek metin olarak gelir; LLM'in dizi yerine düz metin göndermesi de böylece sorun çıkarmaz.
        var statuses = new List<int>();
        var statusStr = query.Status;
        if (!string.IsNullOrWhiteSpace(statusStr))
        {
            var splitStatuses = statusStr.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var rawStatus in splitStatuses)
            {
                if (!TryResolveEnumValue<HepsiburadaQuestionStatus>(rawStatus, out var status) || status is null)
                    return ([], null, $"status geçersiz: '{rawStatus}'. Geçerli değerler: {string.Join(", ", Enum.GetNames<HepsiburadaQuestionStatus>())} veya 1-4 arası sayısal karşılığı.");

                if (!statuses.Contains(status.Value))
                    statuses.Add(status.Value);
            }
        }

        return (statuses, sortBy, null);
    }

    // Hepsiburada sayısal enum bekler; kullanıcı/LLM enum adını da gönderebildiği için ikisi de kabul edilir.
    private static bool TryResolveEnumValue<TEnum>(string? rawValue, out int? value) where TEnum : struct, Enum
    {
        value = null;
        if (string.IsNullOrWhiteSpace(rawValue))
            return true;

        if (!Enum.TryParse<TEnum>(rawValue.Trim(), ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            return false;

        value = Convert.ToInt32(parsed, CultureInfo.InvariantCulture);
        return true;
    }

    private static string BuildQuestionsPath(HepsiburadaQuestionQuery query, IReadOnlyList<int> statuses, int? sortBy)
    {
        var parts = new List<string>
        {
            $"page={query.Page}",
            $"size={query.Size}",
            $"desc={(query.Desc ? "true" : "false")}"
        };

        if (query.Source.HasValue)
            parts.Add($"source={query.Source.Value}");

        AddIfNotEmpty(parts, "subject", query.Subject);
        AddIfNotEmpty(parts, "minCreatedAt", FormatQuestionDate(query.MinCreatedAt));
        AddIfNotEmpty(parts, "maxCreatedAt", FormatQuestionDate(query.MaxCreatedAt));
        AddIfNotEmpty(parts, "minModifiedAt", FormatQuestionDate(query.MinModifiedAt));
        AddIfNotEmpty(parts, "maxModifiedAt", FormatQuestionDate(query.MaxModifiedAt));

        if (query.IssueNumber.HasValue)
            parts.Add($"issueNumber={query.IssueNumber.Value}");

        // Hepsiburada birden fazla durumu tekrarlanan status parametresiyle bekler (status=1&status=2).
        parts.AddRange(statuses.Select(status => $"status={status}"));

        AddIfNotEmpty(parts, "search", query.Search);

        if (sortBy.HasValue)
            parts.Add($"sortBy={sortBy.Value}");

        return $"/issues?{string.Join("&", parts)}";
    }

    private static string? ValidateAnswerRequest(HepsiburadaAnswerQuestionRequest request)
    {
        if (request.IssueNumber is null or <= 0)
            return "issueNumber zorunludur ve 0'dan büyük olmalıdır.";

        var answer = request.Answer?.Trim();
        if (string.IsNullOrEmpty(answer))
            return "answer zorunludur.";

        if (answer.Length > MaxQuestionAnswerLength)
            return $"answer en fazla {MaxQuestionAnswerLength} karakter olabilir.";

        foreach (var file in request.Files ?? [])
        {
            if (string.IsNullOrWhiteSpace(file.FileName))
                return "Her dosya için fileName zorunludur.";

            if (string.IsNullOrWhiteSpace(file.ContentBase64))
                return $"{file.FileName} için contentBase64 zorunludur.";

            if (!IsValidBase64(file.ContentBase64))
                return $"{file.FileName} için contentBase64 geçerli bir Base64 değeri değil.";

            if (!string.IsNullOrWhiteSpace(file.ContentType) && !MediaTypeHeaderValue.TryParse(file.ContentType.Trim(), out _))
                return $"{file.FileName} için contentType geçerli bir MIME tipi değil.";
        }

        return null;
    }

    /// <summary>
    /// Hepsiburada cevabı multipart/form-data bekler: "Answer" metin alanı ve opsiyonel "file[]" ekleri.
    /// </summary>
    private static MultipartFormDataContent BuildAnswerContent(HepsiburadaAnswerQuestionRequest request)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(request.Answer!.Trim(), Encoding.UTF8), "Answer" }
        };

        foreach (var file in request.Files ?? [])
        {
            var fileContent = new ByteArrayContent(Convert.FromBase64String(file.ContentBase64.Trim()));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType.Trim());
            content.Add(fileContent, "file[]", file.FileName.Trim());
        }

        return content;
    }

    private static bool IsValidBase64(string value)
    {
        var trimmed = value.Trim();
        var buffer = new byte[trimmed.Length];
        return Convert.TryFromBase64String(trimmed, buffer, out _);
    }

    // Liste yanıtının kök şeması belgelenmediğinden hem düz dizi hem de yaygın sarmalayıcı alanlar desteklenir.
    private static int? TryResolveQuestionCount(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
                return root.GetArrayLength();

            if (root.ValueKind != JsonValueKind.Object)
                return null;

            foreach (var propertyName in new[] { "data", "items", "issues" })
            {
                if (root.TryGetProperty(propertyName, out var element) && element.ValueKind == JsonValueKind.Array)
                    return element.GetArrayLength();
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Satıcıya Sor tarih filtreleri ISO 8601 biçiminde gönderilir.
    private static string? FormatQuestionDate(DateTime? value) =>
        value?.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
}
