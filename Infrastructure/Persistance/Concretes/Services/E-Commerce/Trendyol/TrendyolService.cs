using Application.Constants;
using Application.DTOs.Trendyol;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Persistance.Concretes.Services;

/// <summary>
/// Trendyol marketplace entegrasyon servisi.
/// Basic Auth ile HttpClient oluşturur, Q&amp;A sorgu/cevap ve senkronizasyon işlemlerini yürütür.
/// </summary>
public class TrendyolService : ITrendyolService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string TrendyolApiBase = "https://apigw.trendyol.com/integration";
    private const string TrendyolPlatformName = "Trendyol";

    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ICustomerRepository _customerRepository;
    private readonly ICustomerDescriptionRepository _customerDescriptionRepository;
    private readonly IIntegrationCustomerRepository _integrationCustomerRepository;
    private readonly IConversationRepository _conversationRepository;
    private readonly IMessageRepository _messageRepository;
    private readonly IUserIntegrationUserSocialMediaAccountRepository _userIntSmaRepository;
    private readonly ISocialMediaAccountRepository _socialMediaAccountRepository;
    private readonly IProductRepository _productRepository;
    private readonly IRepository<ProductEmbedding> _embeddingRepository;
    private readonly IProductIndexingService _indexingService;

    public TrendyolService(
        IIntegrationPropertyRepository integrationPropertyRepository,
        IHttpClientFactory httpClientFactory,
        ICustomerRepository customerRepository,
        ICustomerDescriptionRepository customerDescriptionRepository,
        IIntegrationCustomerRepository integrationCustomerRepository,
        IConversationRepository conversationRepository,
        IMessageRepository messageRepository,
        IUserIntegrationUserSocialMediaAccountRepository userIntSmaRepository,
        ISocialMediaAccountRepository socialMediaAccountRepository,
        IProductRepository productRepository,
        IRepository<ProductEmbedding> embeddingRepository,
        IProductIndexingService indexingService)
    {
        _integrationPropertyRepository = integrationPropertyRepository;
        _httpClientFactory = httpClientFactory;
        _customerRepository = customerRepository;
        _customerDescriptionRepository = customerDescriptionRepository;
        _integrationCustomerRepository = integrationCustomerRepository;
        _conversationRepository = conversationRepository;
        _messageRepository = messageRepository;
        _userIntSmaRepository = userIntSmaRepository;
        _socialMediaAccountRepository = socialMediaAccountRepository;
        _productRepository = productRepository;
        _embeddingRepository = embeddingRepository;
        _indexingService = indexingService;
    }

    // ══════════════════════════════════════
    //  CLIENT & CONNECTION
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol API için Basic Auth ve User-Agent header'ları ayarlanmış HttpClient döndürür.
    /// IntegrationProperties'den ApiKey, ApiSecret ve SupplierId değerlerini okur.
    /// </summary>
    public async Task<HttpClient> GetTrendyolClientAsync(Guid integrationUserId, Guid companyId)
    {
        var props = await GetPropertiesAsync(integrationUserId, companyId);

        var apiKey = props.ApiKey;
        var apiSecret = props.ApiSecret;
        var supplierId = props.SupplierId;

        var client = _httpClientFactory.CreateClient("Trendyol");

        string authorizationHeader = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", authorizationHeader);

        client.DefaultRequestHeaders.Add("User-Agent", $"{supplierId}-SelfIntegration");

        return client;
    }
    /// <summary>
    /// Trendyol bağlantısını test eder.
    /// Sorular endpoint'ine istek atar, 403 dönmezse bağlantı geçerlidir.
    /// </summary>
    public async Task<bool> TestTrendyolAsync(Guid integrationUserId, Guid companyId)
    {
        try
        {
            var props = await GetPropertiesAsync(integrationUserId, companyId);

            var now = DateTimeOffset.UtcNow;
            var endDate = now.ToUnixTimeMilliseconds();
            var startDate = now.AddDays(-7).ToUnixTimeMilliseconds();

            var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/filter" +
                      $"?startDate={startDate}&endDate={endDate}&status=ANSWERED&page=0&size=1";

            using var client = await GetTrendyolClientAsync(integrationUserId, companyId);
            var response = await client.GetAsync(url);

            return response.StatusCode != System.Net.HttpStatusCode.Forbidden;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Trendyol marka listesini sayfalı olarak çeker.
    /// GET /sapigw/brands?page={page}&amp;size={size}
    /// </summary>
    public async Task<List<TrendyolBrand>> GetBrandsAsync(TrendyolGetBrandsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync($"https://api.trendyol.com/sapigw/brands?page={request.Page}&size={request.Size}");
        response.EnsureSuccessStatusCode();

        var jsonResponse = await response.Content.ReadAsStringAsync();
        var result = JsonConvert.DeserializeObject<List<TrendyolBrand>>(jsonResponse);
        return result ?? [];
    }

    // ══════════════════════════════════════
    //  Q&A - MÜŞTERI SORULARI
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol müşteri sorularını filtreli olarak çeker.
    /// GET /integration/qna/sellers/{sellerId}/questions/filter
    /// </summary>
    public async Task<TrendyolQuestionsPagedResponse> GetQuestionsAsync(TrendyolQuestionsFilterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var queryParams = new List<string>
        {
            $"page={request.Page}",
            $"size={request.Size}"
        };

        if (!string.IsNullOrWhiteSpace(request.Barcode))
            queryParams.Add($"barcode={Uri.EscapeDataString(request.Barcode)}");

        if (request.StartDate.HasValue)
        {
            var startEpoch = new DateTimeOffset(DateTime.SpecifyKind(request.StartDate.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
            queryParams.Add($"startDate={startEpoch}");
        }

        if (request.EndDate.HasValue)
        {
            var endEpoch = new DateTimeOffset(DateTime.SpecifyKind(request.EndDate.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
            queryParams.Add($"endDate={endEpoch}");
        }

        if (request.Status.HasValue)
            queryParams.Add($"status={request.Status.Value}");

        if (request.OrderByField.HasValue)
            queryParams.Add($"orderByField={request.OrderByField.Value}");

        if (request.OrderByDirection.HasValue)
            queryParams.Add($"orderByDirection={request.OrderByDirection.Value}");

        var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/filter?{string.Join("&", queryParams)}";

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolQuestionsPagedResponse>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol soru listesi okunamadı.");

        return result;
    }

    /// <summary>
    /// Trendyol müşteri sorusunu ID ile çeker.
    /// GET /integration/qna/sellers/{sellerId}/questions/{id}
    /// </summary>
    public async Task<TrendyolQuestionDto> GetQuestionByIdAsync(TrendyolGetQuestionByIdRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/{request.QuestionId}";

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolQuestionDto>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol soru detayı okunamadı.");

        return result;
    }

    /// <summary>
    /// Trendyol müşteri sorusunu cevaplar.
    /// POST /integration/qna/sellers/{sellerId}/questions/{questionId}/answers
    /// Cevap metni 10-2000 karakter arasında olmalıdır.
    /// </summary>
    public async Task<TrendyolAnswerQuestionResponse> AnswerQuestionAsync(TrendyolAnswerQuestionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Text))
            throw new ArgumentException("Cevap metni boş olamaz.", nameof(request));

        if (request.Text.Length < 10)
            throw new ArgumentException("Cevap metni en az 10 karakter olmalıdır.", nameof(request));

        if (request.Text.Length > 2000)
            throw new ArgumentException("Cevap metni en fazla 2000 karakter olmalıdır.", nameof(request));

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var url = $"{TrendyolApiBase}/qna/sellers/{props.SupplierId}/questions/{request.QuestionId}/answers";

        var body = new { text = request.Text };

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.PostAsJsonAsync(url, body, JsonOptions);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolAnswerQuestionResponse>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol cevap yanıtı okunamadı.");

        return result;
    }

    // ══════════════════════════════════════
    //  PRODUCTS - ÜRÜN İŞLEMLERİ
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol mağaza ürünlerini filtreli olarak çeker.
    /// GET /integration/product/sellers/{sellerId}/products
    /// </summary>
    public async Task<TrendyolProductsPagedResponse> FilterProductsAsync(TrendyolFilterProductsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var queryParams = new List<string>
        {
            $"page={request.Page}",
            $"size={request.Size}"
        };

        if (request.Approved.HasValue)
            queryParams.Add($"approved={request.Approved.Value.ToString().ToLowerInvariant()}");

        if (!string.IsNullOrWhiteSpace(request.Barcode))
            queryParams.Add($"barcode={Uri.EscapeDataString(request.Barcode)}");

        if (request.StartDate.HasValue)
            queryParams.Add($"startDate={request.StartDate.Value}");

        if (request.EndDate.HasValue)
            queryParams.Add($"endDate={request.EndDate.Value}");

        if (request.DateQueryType.HasValue)
            queryParams.Add($"dateQueryType={request.DateQueryType.Value}");

        if (!string.IsNullOrWhiteSpace(request.StockCode))
            queryParams.Add($"stockCode={Uri.EscapeDataString(request.StockCode)}");

        if (request.Archived.HasValue)
            queryParams.Add($"archived={request.Archived.Value.ToString().ToLowerInvariant()}");

        if (!string.IsNullOrWhiteSpace(request.ProductMainId))
            queryParams.Add($"productMainId={Uri.EscapeDataString(request.ProductMainId)}");

        if (request.OnSale.HasValue)
            queryParams.Add($"onSale={request.OnSale.Value.ToString().ToLowerInvariant()}");

        if (request.Rejected.HasValue)
            queryParams.Add($"rejected={request.Rejected.Value.ToString().ToLowerInvariant()}");

        if (request.Blacklisted.HasValue)
            queryParams.Add($"blacklisted={request.Blacklisted.Value.ToString().ToLowerInvariant()}");

        if (request.BrandIds is { Count: > 0 })
        {
            foreach (var brandId in request.BrandIds)
                queryParams.Add($"brandIds={brandId}");
        }

        if (request.SpecialConsumptionTax.HasValue)
            queryParams.Add($"specialConsumptionTax={request.SpecialConsumptionTax.Value}");

        var url = $"{TrendyolApiBase}/product/sellers/{props.SupplierId}/products?{string.Join("&", queryParams)}";

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolProductsPagedResponse>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol ürün listesi okunamadı.");

        return result;
    }

    // ══════════════════════════════════════
    //  ORDERS - SİPARİŞ İŞLEMLERİ
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol sipariş paketlerini filtreli olarak çeker.
    /// GET /integration/order/sellers/{sellerId}/orders
    /// </summary>
    public async Task<TrendyolShipmentPackagesPagedResponse> GetShipmentPackagesAsync(TrendyolShipmentPackagesFilterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var props = await GetPropertiesAsync(request.IntegrationUserId, request.CompanyId);

        var queryParams = new List<string>
        {
            $"page={request.Page}",
            $"size={request.Size}"
        };

        if (request.StartDate.HasValue)
            queryParams.Add($"startDate={request.StartDate.Value}");

        if (request.EndDate.HasValue)
            queryParams.Add($"endDate={request.EndDate.Value}");

        if (!string.IsNullOrWhiteSpace(request.OrderNumber))
            queryParams.Add($"orderNumber={Uri.EscapeDataString(request.OrderNumber)}");

        if (request.Status.HasValue)
            queryParams.Add($"status={request.Status.Value}");

        if (request.OrderByField.HasValue)
            queryParams.Add($"orderByField={request.OrderByField.Value}");

        if (request.OrderByDirection.HasValue)
            queryParams.Add($"orderByDirection={request.OrderByDirection.Value}");

        if (request.ShipmentPackageIds is { Count: > 0 })
        {
            foreach (var packageId in request.ShipmentPackageIds)
                queryParams.Add($"shipmentPackageIds={packageId}");
        }

        var url = $"{TrendyolApiBase}/order/sellers/{props.SupplierId}/orders?{string.Join("&", queryParams)}";

        using var client = await GetTrendyolClientAsync(request.IntegrationUserId, request.CompanyId);
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TrendyolShipmentPackagesPagedResponse>(JsonOptions)
            ?? throw new InvalidOperationException("Trendyol sipariş paketleri okunamadı.");

        return result;
    }

    // ══════════════════════════════════════
    //  SYNC - ÜRÜN SENKRONİZASYONU
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol'daki tüm ürünleri sayfa sayfa çeker ve DB'deki Product tablosuna senkronize eder.
    /// Unique key: CompanyId + Barcode.
    /// Yeni ürün ekler, mevcut olanları günceller, stok değişimlerini takip eder.
    /// </summary>
    public async Task<TrendyolSyncProductsResponse> SyncProductsAsync(TrendyolSyncProductsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // 1. Trendyol'dan tüm ürünleri sayfa sayfa çek
        var allTrendyolProducts = new List<TrendyolProductDto>();
        int currentPage = 0;
        const int pageSize = 200;
        int totalPages;

        do
        {
            var filterRequest = new TrendyolFilterProductsRequest(
                request.IntegrationUserId,
                request.CompanyId,
                Approved: request.Approved,
                OnSale: request.OnSale,
                Archived: request.Archived,
                Page: currentPage,
                Size: pageSize);

            var pageResponse = await FilterProductsAsync(filterRequest);
            allTrendyolProducts.AddRange(pageResponse.Content);

            totalPages = pageResponse.TotalPages;
            currentPage++;
        }
        while (currentPage < totalPages);

        // 2. DB'deki mevcut ürünleri çek (CompanyId + IntegrationUserId bazlı, tracking açık)
        var existingProducts = await _productRepository
            .GetWhere(p => p.CompanyId == request.CompanyId
                && p.IntegrationUserId == request.IntegrationUserId, tracking: true)
            .ToListAsync();

        var existingByBarcode = existingProducts
            .Where(p => !string.IsNullOrEmpty(p.Barcode))
            .ToDictionary(p => p.Barcode!, p => p);

        var errors = new List<string>();
        int newCount = 0;
        int updatedCount = 0;
        int stockChangedCount = 0;
        int skippedNoBarcode = 0;
        var processedBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 3. Her Trendyol ürünü için DB'ye yaz
        foreach (var tp in allTrendyolProducts)
        {
            if (string.IsNullOrWhiteSpace(tp.Barcode))
            {
                skippedNoBarcode++;
                continue;
            }

            // Aynı barkodu tekrar işleme
            if (!processedBarcodes.Add(tp.Barcode))
                continue;

            try
            {
                if (existingByBarcode.TryGetValue(tp.Barcode, out var existing))
                {
                    bool stockChanged = existing.Stock != tp.Quantity;

                    UpdateProductFromTrendyol(existing, tp);
                    _productRepository.Update(existing);
                    updatedCount++;

                    if (stockChanged)
                        stockChangedCount++;
                }
                else
                {
                    var newProduct = CreateProductFromTrendyol(tp, request.CompanyId, request.IntegrationUserId);
                    await _productRepository.AddAsync(newProduct);
                    newCount++;
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Ürün işlenirken hata: {tp.Barcode} - {ex.Message}");
            }
        }

        await _productRepository.SaveChangesAsync();

        return new TrendyolSyncProductsResponse(
            allTrendyolProducts.Count,
            newCount,
            updatedCount,
            stockChangedCount,
            skippedNoBarcode,
            errors);
    }

    /// <summary>
    /// Trendyol API'deki ürünler ile DB'deki ürünleri karşılaştırarak senkronizasyon sağlık durumunu döner.
    /// Barcode bazlı eşleşme yapar; toplam, eksik ve embedding durumu bilgisi verir.
    /// </summary>
    public async Task<TrendyolProductSyncHealthResponse> GetProductSyncHealthAsync(TrendyolProductSyncHealthRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Trendyol'daki toplam ürün sayısını öğrenmek için ilk sayfayı çek
        var firstPage = await FilterProductsAsync(new TrendyolFilterProductsRequest(
            request.IntegrationUserId, request.CompanyId, Page: 0, Size: 1,Archived:false,Blacklisted:false,OnSale:true));

        int totalInTrendyol = (int)firstPage.TotalElements;

        // Trendyol'dan tüm barkodları topla (sayfa sayfa)
        var trendyolBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int currentPage = 0;
        const int pageSize = 200;
        int totalPages;

        do
        {
            var pageResponse = await FilterProductsAsync(new TrendyolFilterProductsRequest(
                request.IntegrationUserId, request.CompanyId, Page: currentPage, Size: pageSize));

            foreach (var product in pageResponse.Content)
            {
                if (!string.IsNullOrWhiteSpace(product.Barcode))
                    trendyolBarcodes.Add(product.Barcode);
            }

            totalPages = pageResponse.TotalPages;
            currentPage++;
        }
        while (currentPage < totalPages);

        // DB'deki ürünleri sorgula
        var dbQuery = _productRepository
            .GetWhere(p => p.CompanyId == request.CompanyId
                && p.IntegrationUserId == request.IntegrationUserId, tracking: false);

        int totalInDb = await dbQuery.CountAsync();

        // DB'deki barkodları al
            var existingBarcodes = await dbQuery
            .Where(p => !string.IsNullOrEmpty(p.Barcode))
            .Select(p => p.Barcode!)
            .ToListAsync();

        var existingBarcodeSet = new HashSet<string>(existingBarcodes, StringComparer.OrdinalIgnoreCase);

        // Trendyol'da olup DB'de olmayan ürünleri say
        int missingInDb = trendyolBarcodes.Count(b => !existingBarcodeSet.Contains(b));

        // Embedding durumu
        var dbProductIds = await dbQuery.Select(p => p.Id).ToListAsync();
        int totalEmbedded = await _embeddingRepository
            .GetWhere(e => dbProductIds.Contains(e.ProductId), tracking: false)
            .CountAsync();

        int missingEmbeddings = totalInDb - totalEmbedded;

        int totalWithBarcode = trendyolBarcodes.Count;
        int matchedInDb = totalWithBarcode - missingInDb;

        float overallRatio = totalWithBarcode > 0
            ? (float)totalEmbedded / totalWithBarcode * 100f
            : 100f;

        string message = overallRatio >= 100f
            ? "Sistem %100 güncel."
            : overallRatio >= 80f
                ? $"Sistem %{overallRatio:F1} güncel. {missingInDb} ürün DB'de eksik, {missingEmbeddings} embedding eksik."
                : $"Sistem %{overallRatio:F1} güncel. {missingInDb} ürün DB'de eksik, {missingEmbeddings} embedding eksik. Senkronizasyon gerekli.";

        return new TrendyolProductSyncHealthResponse(
            TotalInTrendyol: totalInTrendyol,
            TotalInDb: totalInDb,
            TotalEmbedded: totalEmbedded,
            MissingInDb: missingInDb,
            MissingEmbeddings: missingEmbeddings,
            SyncRatioPercent: MathF.Round(overallRatio, 1),
            Message: message);
    }

    /// <summary>
    /// Trendyol ürünlerini DB'ye senkronize eder ve ardından embedding eksik ürünleri indexler.
    /// Tam pipeline: Sync + Index.
    /// </summary>
    public async Task<TrendyolSyncProductsResponse> SyncAndReportProductsAsync(TrendyolSyncProductsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // 1. Ürünleri senkronize et
        var syncResult = await SyncProductsAsync(request);

        // 2. Embedding eksik ürünleri indexle
        var pendingProducts = await _productRepository
            .GetWhere(p => p.CompanyId == request.CompanyId
                && p.IntegrationUserId == request.IntegrationUserId, tracking: false)
            .Select(p => p.Id)
            .ToListAsync();

        var embeddedIds = await _embeddingRepository
            .GetWhere(e => pendingProducts.Contains(e.ProductId), tracking: false)
            .Select(e => e.ProductId)
            .ToListAsync();

        var embeddedSet = new HashSet<Guid>(embeddedIds);
        var missingIds = pendingProducts.Where(id => !embeddedSet.Contains(id)).ToList();

        if (missingIds.Count > 0)
            await _indexingService.IndexBatchAsync(missingIds);

        return syncResult;
    }

    // ══════════════════════════════════════
    //  SYNC - SORU SENKRONİZASYONU
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol sorularını çeker, her soru için:
    /// 1. Müşteri kaydı açar (veya mevcut olanı bulur)
    /// 2. CustomerDescription oluşturur
    /// 3. IntegrationCustomer bağlantısı kurar
    /// 4. Conversation oluşturur
    /// 5. Soru metnini ilk mesaj olarak kaydeder
    /// CompanyId bazında çalışır.
    /// </summary>
    public async Task<TrendyolSyncQuestionsResponse> SyncQuestionsAsync(TrendyolSyncQuestionsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // UserIntegrationUserSocialMediaAccount'u companyId + integrationUserId ile bul
        var userIntSma = await _userIntSmaRepository
            .GetWhere(x => x.CompanyId == request.CompanyId && x.IntegrationUserId == request.IntegrationUserId, tracking: false)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Bu şirket için Trendyol UserIntegrationUserSocialMediaAccount kaydı bulunamadı.");

        // SocialMediaAccount'u bul (Trendyol platformu)
        var socialMediaAccount = await _socialMediaAccountRepository
            .GetWhere(s => s.Name == TrendyolPlatformName && !s.IsBlocked, tracking: false)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Trendyol sosyal medya hesabı bulunamadı.");

        // Soruları Trendyol API'den çek
        var filterRequest = new TrendyolQuestionsFilterRequest(
            request.IntegrationUserId,
            request.CompanyId,
            Size: request.Size,
            Page: request.Page,
            StartDate: request.StartDate,
            EndDate: request.EndDate,
            Status: request.Status);

        var questionsResponse = await GetQuestionsAsync(filterRequest);

        var details = new List<TrendyolSyncedQuestionDetail>();
        int newCustomersCreated = 0;
        int newConversationsCreated = 0;
        int newMessagesCreated = 0;
        int skippedAlreadyExists = 0;

        foreach (var question in questionsResponse.Content)
        {
            var platformAccountId = question.CustomerId.ToString();

            // Aynı soru için conversation zaten var mı kontrol et (PlatformMessageId ile)
            var existingConversationMessage = await _messageRepository
                .GetWhere(m => m.PlatformMessageId == question.Id.ToString()
                    && m.Conversation != null
                    && m.Conversation.CompanyId == request.CompanyId, tracking: false)
                .FirstOrDefaultAsync();

            if (existingConversationMessage is not null)
            {
                skippedAlreadyExists++;
                continue;
            }

            // 1. Müşteri bul veya oluştur (PlatformAccountId = Trendyol customerId)
            bool isNewCustomer = false;
            var customer = await _customerRepository
                .GetWhere(c => c.CompanyId == request.CompanyId
                    && c.PlatformAccountId == platformAccountId
                    && c.PlatformName == TrendyolPlatformName, tracking: false)
                .FirstOrDefaultAsync();

            if (customer is null)
            {
                isNewCustomer = true;
                var now = DateTime.Now;
                var customerName = question.ShowUserName && !string.IsNullOrWhiteSpace(question.UserName)
                    ? question.UserName
                    : $"Trendyol Müşteri #{question.CustomerId}";

                customer = new Customer
                {
                    Id = Guid.NewGuid(),
                    UserId = request.UserId,
                    SocialMediaAccountId = socialMediaAccount.Id,
                    CompanyId = request.CompanyId,
                    CustomerTypeId = CustomerTypeDefaults.Def,
                    PlatformAccountId = platformAccountId,
                    PlatformUsername = customerName,
                    PlatformName = TrendyolPlatformName,
                    Status = 1,
                    IsBlocked = false,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _customerRepository.AddAsync(customer);
                await _customerRepository.SaveChangesAsync();

                // CustomerDescription oluştur
                var nameParts = customerName.Split(' ', 2);
                var description = new CustomerDescription
                {
                    Id = Guid.NewGuid(),
                    CustomerId = customer.Id,
                    LangCode = "tr",
                    FirstName = nameParts[0],
                    LastName = nameParts.Length > 1 ? nameParts[1] : null,
                    Description = $"Trendyol üzerinden soru senkronizasyonu ile oluşturuldu",
                    IsIndividualCustomer = true,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _customerDescriptionRepository.AddAsync(description);
                await _customerDescriptionRepository.SaveChangesAsync();

                // IntegrationCustomer bağlantısı
                var integrationCustomer = new IntegrationCustomer
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    IntegrationUserId = request.IntegrationUserId,
                    CustomerId = customer.Id,
                    CreatedUserId = request.UserId.ToString(),
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _integrationCustomerRepository.AddAsync(integrationCustomer);
                await _integrationCustomerRepository.SaveChangesAsync();

                newCustomersCreated++;
            }

            // 2. Conversation oluştur
            var conversationNow = DateTime.Now;
            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                UserIntegrationUserSocialMediaAccountId = userIntSma.Id,
                CustomerId = customer.Id,
                CompanyId = request.CompanyId,
                ConversationTypeId = ConversationTypeDefaults.Trendyol,
                IsFavorite = false,
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                IsEscalateToHuman = false,
                IsTest = false,
                CreatedDate = conversationNow,
                UpdatedDate = conversationNow
            };

            await _conversationRepository.AddAsync(conversation);
            await _conversationRepository.SaveChangesAsync();
            newConversationsCreated++;

            // 3. Soru metnini mesaj olarak kaydet
            Guid? messageId = null;
            if (!string.IsNullOrWhiteSpace(question.Text))
            {
                var messageContent = question.Text;
                if (!string.IsNullOrWhiteSpace(question.ProductName))
                    messageContent = $"[{question.ProductName}] {messageContent}";

                var message = new Message
                {
                    Id = Guid.NewGuid(),
                    ConversationId = conversation.Id,
                    PlatformMessageId = question.Id.ToString(),
                    MessageContent = messageContent + "\n Ürün Adı : "+ question.ProductName
                    + "\n Ürün Main Id :" + question.ProductMainId,
                    Source = nameof(AiMessageSource.user),
                    IsRead = false,
                    File = question.ImageUrl,
                    CreatedDate = conversationNow,
                    UpdatedDate = conversationNow
                };

                await _messageRepository.AddAsync(message);
                await _messageRepository.SaveChangesAsync();

                // Conversation'ın son mesaj bilgisini güncelle
                conversation = await _conversationRepository.GetByIdAsync(conversation.Id);
                if (conversation is not null)
                {
                    conversation.LastMessageId = message.Id;
                    conversation.LastMessageDate = conversationNow;
                    _conversationRepository.Update(conversation);
                    await _conversationRepository.SaveChangesAsync();
                }

                messageId = message.Id;
                newMessagesCreated++;
            }

            details.Add(new TrendyolSyncedQuestionDetail(
                question.Id,
                customer.Id,
                conversation.Id,
                messageId,
                isNewCustomer,
                true));
        }

        return new TrendyolSyncQuestionsResponse(
            questionsResponse.Content.Count,
            newCustomersCreated,
            newConversationsCreated,
            newMessagesCreated,
            skippedAlreadyExists,
            details);
    }

    // ══════════════════════════════════════
    //  PRIVATE HELPERS
    // ══════════════════════════════════════

    private async Task<TrendyolConnectionProps> GetPropertiesAsync(Guid integrationUserId, Guid companyId)
    {
        var properties = await _integrationPropertyRepository
            .GetWhere(p => p.IntegrationUserId == integrationUserId && p.CompanyId == companyId, tracking: false)
            .ToListAsync();

        var apiKey = properties
            .FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolApiKey.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol ApiKey bulunamadı.");

        var apiSecret = properties
            .FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolApiSecret.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol ApiSecret bulunamadı.");

        var supplierId = properties
            .FirstOrDefault(p => p.Key == IntegrationConstants.IntegrationPropertyKey.TrendyolSupplierId.ToKey())?.Value
            ?? throw new InvalidOperationException("Trendyol SupplierId bulunamadı.");

        return new TrendyolConnectionProps(supplierId, apiKey, apiSecret);
    }

    private sealed record TrendyolConnectionProps(string SupplierId, string ApiKey, string ApiSecret);

    /// <summary>
    /// Trendyol ürün bilgisinden yeni Product entity'si oluşturur.
    /// </summary>
    private static Product CreateProductFromTrendyol(TrendyolProductDto tp, Guid companyId, Guid integrationUserId)
    {
        var now = DateTime.Now;
        var imageUrl = tp.Images?.FirstOrDefault()?.Url;
        var additionalImages = tp.Images?.Skip(1).Select(i => i.Url).Where(u => u is not null).ToList();

        return new Product
        {
            Id = Guid.NewGuid(),
            ProductCode = tp.ProductCode.ToString(),
            Name = tp.Title ?? string.Empty,
            Description = tp.Description,
            ImageUrl = imageUrl,
            ProductUrl = tp.ProductUrl,
            Brand = tp.Brand,
            Category = tp.CategoryName,
            Price = (decimal)tp.ListPrice,
            SalePrice = (decimal)tp.SalePrice,
            Currency = "TRY",
            Availability = tp.Quantity > 0 ? "in stock" : "out of stock",
            Condition = "new",
            ItemGroupId = tp.ProductMainId,
            Color = tp.Color,
            Size = tp.Size,
            Barcode = tp.Barcode,
            ItemCode = tp.StockCode,
            ItemIntegrationId = 0,
            Stock = tp.Quantity,
            AdditionalImages = additionalImages is { Count: > 0 }
                ? System.Text.Json.JsonSerializer.Serialize(additionalImages)
                : null,
            ContentHash = null,
            CompanyId = companyId,
            IntegrationUserId = integrationUserId,
            IsActive = tp.Onsale && !tp.Archived,
            LastSyncedAt = now,
            CreatedDate = now,
            UpdatedDate = now
        };
    }

    /// <summary>
    /// Mevcut Product entity'sini Trendyol ürün bilgisiyle günceller.
    /// </summary>
    private static void UpdateProductFromTrendyol(Product existing, TrendyolProductDto tp)
    {
        var imageUrl = tp.Images?.FirstOrDefault()?.Url;
        var additionalImages = tp.Images?.Skip(1).Select(i => i.Url).Where(u => u is not null).ToList();

        existing.ProductCode = tp.ProductCode.ToString();
        existing.Name = tp.Title ?? string.Empty;
        existing.Description = tp.Description;
        existing.ImageUrl = imageUrl;
        existing.ProductUrl = tp.ProductUrl;
        existing.Brand = tp.Brand;
        existing.Category = tp.CategoryName;
        existing.Price = (decimal)tp.ListPrice;
        existing.SalePrice = (decimal)tp.SalePrice;
        existing.Availability = tp.Quantity > 0 ? "in stock" : "out of stock";
        existing.ItemGroupId = tp.ProductMainId;
        existing.Color = tp.Color;
        existing.Size = tp.Size;
        existing.Barcode = tp.Barcode;
        existing.ItemCode = tp.StockCode;
        existing.Stock = tp.Quantity;
        existing.AdditionalImages = additionalImages is { Count: > 0 }
            ? System.Text.Json.JsonSerializer.Serialize(additionalImages)
            : null;
        existing.IsActive = tp.Onsale && !tp.Archived;
        existing.LastSyncedAt = DateTime.Now;
        existing.UpdatedDate = DateTime.Now;
    }
}
