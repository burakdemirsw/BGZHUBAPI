using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Çiçeksepeti ürün, stok-fiyat, sipariş, fatura, iade ve ürün sorusu operasyonları.
/// Kimlik doğrulama <c>x-api-key</c> header'ı ile yapılır; <c>User-Agent</c> satıcı id (+ entegratör adı) taşır.
/// </summary>
public class CicekSepetiService : ICicekSepetiService
{
    public const string ProviderCode = "ciceksepeti";

    private const string ProductsToolName = "ciceksepeti_get_products";
    private const string UpdatePriceAndStockToolName = "ciceksepeti_update_price_and_stock";
    private const string BatchStatusToolName = "ciceksepeti_get_batch_status";
    private const string OrdersToolName = "ciceksepeti_get_orders";
    private const string SendInvoiceToolName = "ciceksepeti_send_invoice";
    private const string ClaimsToolName = "ciceksepeti_get_claims";
    private const string RefundReceivedToolName = "ciceksepeti_mark_refund_received";
    private const string CustomerQuestionsToolName = "ciceksepeti_get_customer_questions";
    private const string AnswerCustomerQuestionToolName = "ciceksepeti_answer_customer_question";
    private const string QuestionActionsToolName = "ciceksepeti_get_question_actions";

    private const string DefaultBaseUrl = "https://apis.ciceksepeti.com/api/v1/";
    private const int MaxProductPageSize = 60;
    private const int MaxPriceAndStockItems = 200;
    private const int MaxOrderPageSize = 100;
    private const int MaxClaimPageSize = 100;
    private static readonly TimeSpan MaxOrderDateRange = TimeSpan.FromDays(14);
    private static readonly TimeSpan MaxClaimDateRange = TimeSpan.FromDays(31);
    private static readonly TimeSpan MaxQuestionDateRange = TimeSpan.FromDays(32);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Çiçeksepeti opsiyonel alanların null gönderilmesini "değeri sil" gibi yorumlayabildiği için boş alanlar hiç yazılmaz.
    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<CicekSepetiService> _logger;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;

    public CicekSepetiService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<CicekSepetiService> logger,
        IExtensionRequestLogContextAccessor contextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
        _contextAccessor = contextAccessor;
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürünleri GET /Products ile sayfalı listeler.
    /// </summary>
    public Task<CicekSepetiProductListResponse> GetProductsAsync(Guid companyId, CicekSepetiProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 1)
            throw AppErrors.CicekSepetiInvalidRequest("page 1 veya daha büyük olmalıdır.");

        if (query.PageSize is < 1 or > MaxProductPageSize)
            throw AppErrors.CicekSepetiInvalidRequest($"pageSize 1 ile {MaxProductPageSize} arasında olmalıdır.");

        var parameters = new List<string> { $"Page={query.Page}", $"PageSize={query.PageSize}" };
        AddIfPresent(parameters, "ProductStatus", query.ProductStatus);
        AddIfPresent(parameters, "SortMethod", query.SortMethod);
        AddIfNotEmpty(parameters, "StockCode", query.StockCode);
        AddIfNotEmpty(parameters, "variantName", query.VariantName);

        return SendTypedAsync<CicekSepetiProductListResponse>(companyId, HttpMethod.Get, $"Products?{string.Join("&", parameters)}", null, ProductsToolName, cancellationToken);
    }

    /// <summary>
    /// Stok ve fiyatı PUT /Products/price-and-stock ile günceller. Aynı gövde 30 dakikada bir kez gönderilebilir.
    /// </summary>
    public Task<CicekSepetiBatchResponse> UpdatePriceAndStockAsync(Guid companyId, CicekSepetiUpdatePriceAndStockRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        if (items.Count == 0)
            throw AppErrors.CicekSepetiInvalidRequest("items en az bir kalem içermelidir.");

        if (items.Count > MaxPriceAndStockItems)
            throw AppErrors.CicekSepetiInvalidRequest($"Tek istekte en fazla {MaxPriceAndStockItems} kalem gönderilebilir.");

        foreach (var item in items)
            ValidatePriceAndStockItem(item);

        var duplicateStockCode = items
            .GroupBy(item => item.StockCode!.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1)?.Key;
        if (duplicateStockCode is not null)
            throw AppErrors.CicekSepetiInvalidRequest($"'{duplicateStockCode}' stok kodu istekte birden fazla kez geçiyor.");

        var body = new
        {
            items = items.Select(item => new
            {
                stockCode = item.StockCode!.Trim(),
                stockQuantity = item.StockQuantity,
                listPrice = item.ListPrice,
                salesPrice = item.SalesPrice
            })
        };

        return SendTypedAsync<CicekSepetiBatchResponse>(companyId, HttpMethod.Put, "Products/price-and-stock", body, UpdatePriceAndStockToolName, cancellationToken);
    }

    /// <summary>
    /// İşlem sonucunu GET /Products/batch-status/{batchId} ile getirir.
    /// </summary>
    public Task<CicekSepetiBatchStatusResponse> GetBatchStatusAsync(Guid companyId, string batchId, CancellationToken cancellationToken = default)
    {
        var id = RequireText(batchId, "batchId");

        return SendTypedAsync<CicekSepetiBatchStatusResponse>(companyId, HttpMethod.Get, $"Products/batch-status/{Uri.EscapeDataString(id)}", null, BatchStatusToolName, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Siparişleri POST /Order/GetOrders ile listeler. Aynı gövde dakikada bir kez gönderilebilir.
    /// </summary>
    public Task<CicekSepetiOrderResponse> GetOrdersAsync(Guid companyId, CicekSepetiOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 0)
            throw AppErrors.CicekSepetiInvalidRequest("page 0 veya daha büyük olmalıdır.");

        if (query.PageSize is < 1 or > MaxOrderPageSize)
            throw AppErrors.CicekSepetiInvalidRequest($"pageSize 1 ile {MaxOrderPageSize} arasında olmalıdır.");

        var hasOrderNumber = query.OrderNo is > 0 || query.OrderItemNo is > 0;
        if (!hasOrderNumber && (!query.StartDate.HasValue || !query.EndDate.HasValue))
            throw AppErrors.CicekSepetiInvalidRequest("orderNo veya orderItemNo verilmezse startDate ve endDate zorunludur.");

        ValidateDateRange(query.StartDate, query.EndDate, MaxOrderDateRange, "startDate", "endDate");

        var body = new
        {
            startDate = query.StartDate,
            endDate = query.EndDate,
            pageSize = query.PageSize,
            page = query.Page,
            statusId = query.StatusId,
            orderNo = query.OrderNo,
            orderItemNo = query.OrderItemNo,
            isOrderStatusActive = query.IsOrderStatusActive
        };

        return SendTypedAsync<CicekSepetiOrderResponse>(companyId, HttpMethod.Post, "Order/GetOrders", body, OrdersToolName, cancellationToken);
    }

    /// <summary>
    /// Faturayı POST /Branch/SendInvoiceMail ile gönderir. Başarıda Çiçeksepeti gövdesiz 200 dönebilir.
    /// </summary>
    public Task<CicekSepetiRawResponse> SendInvoiceAsync(Guid companyId, CicekSepetiSendInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        if (items.Count == 0)
            throw AppErrors.CicekSepetiInvalidRequest("items en az bir fatura içermelidir.");

        foreach (var item in items)
        {
            if (item.OrderItemId is null or <= 0)
                throw AppErrors.CicekSepetiInvalidRequest("orderItemId zorunludur ve 0'dan büyük olmalıdır.");

            if (string.IsNullOrWhiteSpace(item.Document) && string.IsNullOrWhiteSpace(item.DocumentUrl))
                throw AppErrors.CicekSepetiInvalidRequest($"{item.OrderItemId} için document (base64 PDF) veya documentUrl (PDF linki) zorunludur.");

            if (!string.IsNullOrWhiteSpace(item.DocumentUrl) && !IsHttpUrl(item.DocumentUrl))
                throw AppErrors.CicekSepetiInvalidRequest($"{item.OrderItemId} için documentUrl geçerli bir http(s) adresi olmalıdır.");
        }

        var body = new
        {
            items = items.Select(item => new
            {
                orderItemId = item.OrderItemId,
                document = NullIfEmpty(item.Document),
                documentUrl = NullIfEmpty(item.DocumentUrl)
            })
        };

        return SendRawAsync(companyId, HttpMethod.Post, "Branch/SendInvoiceMail", body, SendInvoiceToolName, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // İade
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// İade / değişim siparişlerini POST /Order/getcanceledorders ile listeler.
    /// </summary>
    public Task<CicekSepetiClaimResponse> GetClaimsAsync(Guid companyId, CicekSepetiClaimQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 0)
            throw AppErrors.CicekSepetiInvalidRequest("page 0 veya daha büyük olmalıdır.");

        if (query.PageSize is < 1 or > MaxClaimPageSize)
            throw AppErrors.CicekSepetiInvalidRequest($"pageSize 1 ile {MaxClaimPageSize} arasında olmalıdır.");

        var hasOrderDate = query.StartDate.HasValue || query.EndDate.HasValue;
        var hasCancellationDate = query.CancellationStartDate.HasValue || query.CancellationEndDate.HasValue;
        if (hasOrderDate && hasCancellationDate)
            throw AppErrors.CicekSepetiInvalidRequest("cancellationStartDate/cancellationEndDate ile startDate/endDate birlikte gönderilemez.");

        ValidateDateRange(query.StartDate, query.EndDate, MaxClaimDateRange, "startDate", "endDate");
        ValidateDateRange(query.CancellationStartDate, query.CancellationEndDate, MaxClaimDateRange, "cancellationStartDate", "cancellationEndDate");

        var body = new
        {
            orderItemStatusId = query.OrderItemStatusId,
            pageSize = query.PageSize,
            page = query.Page,
            startDate = query.StartDate,
            endDate = query.EndDate,
            cancellationStartDate = query.CancellationStartDate,
            cancellationEndDate = query.CancellationEndDate
        };

        return SendTypedAsync<CicekSepetiClaimResponse>(companyId, HttpMethod.Post, "Order/getcanceledorders", body, ClaimsToolName, cancellationToken);
    }

    /// <summary>
    /// İadenin teslim alındığını POST /Order/refundprocessstartreceivedprocess ile bildirir.
    /// </summary>
    public Task<CicekSepetiRefundReceivedResponse> MarkRefundReceivedAsync(Guid companyId, CicekSepetiRefundReceivedRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var orderItemIds = (request.OrderItemIds ?? []).Distinct().ToList();
        if (orderItemIds.Count == 0)
            throw AppErrors.CicekSepetiInvalidRequest("orderItemIds en az bir alt sipariş numarası içermelidir.");

        if (orderItemIds.Any(id => id <= 0))
            throw AppErrors.CicekSepetiInvalidRequest("orderItemIds değerleri 0'dan büyük olmalıdır.");

        return SendTypedAsync<CicekSepetiRefundReceivedResponse>(companyId, HttpMethod.Post, "Order/refundprocessstartreceivedprocess", new { orderItemIds }, RefundReceivedToolName, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün soruları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürün sorularını GET /sellerquestions ile listeler. Aynı sorgu 10 saniyede bir kez gönderilebilir.
    /// </summary>
    public Task<CicekSepetiQuestionResponse> GetCustomerQuestionsAsync(Guid companyId, CicekSepetiQuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 0)
            throw AppErrors.CicekSepetiInvalidRequest("page 0 veya daha büyük olmalıdır.");

        if (string.IsNullOrWhiteSpace(query.Id) && (!query.CreateStartDate.HasValue || !query.CreateEndDate.HasValue))
            throw AppErrors.CicekSepetiInvalidRequest("id verilmezse createStartDate ve createEndDate zorunludur.");

        ValidateDateRange(query.CreateStartDate, query.CreateEndDate, MaxQuestionDateRange, "createStartDate", "createEndDate");

        var parameters = new List<string> { $"Page={query.Page}" };
        AddIfNotEmpty(parameters, "Id", query.Id);
        AddIfNotEmpty(parameters, "ProductCode", query.ProductCode);
        AddIfPresent(parameters, "Answered", query.Answered);
        AddIfPresent(parameters, "CreateStartDate", ToUnixTimeMilliseconds(query.CreateStartDate));
        AddIfPresent(parameters, "CreateEndDate", ToUnixTimeMilliseconds(query.CreateEndDate));
        AddIfPresent(parameters, "BranchActionId", query.BranchActionId);
        AddIfPresent(parameters, "AgentActionId", query.AgentActionId);
        AddIfPresent(parameters, "Approve", query.Approve);
        AddIfPresent(parameters, "SortType", query.SortType);
        AddIfPresent(parameters, "SortField", query.SortField);

        return SendTypedAsync<CicekSepetiQuestionResponse>(companyId, HttpMethod.Get, $"sellerquestions?{string.Join("&", parameters)}", null, CustomerQuestionsToolName, cancellationToken);
    }

    /// <summary>
    /// Ürün sorusuna PUT /sellerquestions/{id} ile işlem uygular; alan zorunlulukları BranchActionId'ye göre doğrulanır.
    /// </summary>
    public Task<CicekSepetiRawResponse> AnswerCustomerQuestionAsync(Guid companyId, CicekSepetiAnswerQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var questionId = RequireText(request.QuestionId, "questionId");
        ValidateQuestionAction(request);

        var body = new
        {
            answer = NullIfEmpty(request.Answer),
            branchActionId = request.BranchActionId,
            branchActionDetailId = request.BranchActionDetailId,
            branchDescription = NullIfEmpty(request.BranchDescription)
        };

        return SendRawAsync(companyId, HttpMethod.Put, $"sellerquestions/{Uri.EscapeDataString(questionId)}", body, AnswerCustomerQuestionToolName, cancellationToken);
    }

    /// <summary>
    /// Soru işlem türlerini GET /sellerquestions/actions ile getirir.
    /// </summary>
    public Task<CicekSepetiRawResponse> GetQuestionActionsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => SendRawAsync(companyId, HttpMethod.Get, "sellerquestions/actions", null, QuestionActionsToolName, cancellationToken);

    // ══════════════════════════════════════════════════════════════
    // HTTP çalıştırma
    // ══════════════════════════════════════════════════════════════

    private async Task<T> SendTypedAsync<T>(Guid companyId, HttpMethod method, string path, object? body, string toolName, CancellationToken cancellationToken) where T : new()
    {
        var content = await SendAsync(companyId, method, path, body, toolName, cancellationToken);

        return string.IsNullOrWhiteSpace(content)
            ? new T()
            : JsonSerializer.Deserialize<T>(content, JsonOptions) ?? new T();
    }

    private async Task<CicekSepetiRawResponse> SendRawAsync(Guid companyId, HttpMethod method, string path, object? body, string toolName, CancellationToken cancellationToken)
    {
        var content = await SendAsync(companyId, method, path, body, toolName, cancellationToken);
        return new CicekSepetiRawResponse(true, TryParseJson(content));
    }

    /// <summary>
    /// Tüm Çiçeksepeti HTTP isteklerini tek noktadan atar; router dışından gelen çağrılarda da istek logu doğru tool adıyla yazılır.
    /// Başarısız yanıt <see cref="AppErrors.CicekSepetiApiError"/> olarak fırlatılır.
    /// </summary>
    private async Task<string> SendAsync(Guid companyId, HttpMethod method, string path, object? body, string toolName, CancellationToken cancellationToken)
    {
        var isLocalContext = _contextAccessor.Current == null;
        if (isLocalContext)
            _contextAccessor.Set(companyId, ProviderCode, toolName);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var apiKey = credentials.Require("api_key");
            var baseUrl = ResolveBaseUrl(credentials.Get("base_url"));
            var userAgent = BuildUserAgent(credentials.Get("seller_id"), credentials.Get("integrator_name"));

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
            using var httpRequest = new HttpRequestMessage(method, baseUrl + path);
            httpRequest.Headers.TryAddWithoutValidation("x-api-key", apiKey);
            if (userAgent is not null)
                httpRequest.Headers.TryAddWithoutValidation("User-Agent", userAgent);

            if (body is not null)
                httpRequest.Content = new StringContent(JsonSerializer.Serialize(body, RequestJsonOptions), Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(httpRequest, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Çiçeksepeti isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}, StatusCode={StatusCode}", companyId, toolName, (int)response.StatusCode);
                throw AppErrors.CicekSepetiApiError($"Çiçeksepeti API hata: {(int)response.StatusCode} - {content}");
            }

            return content;
        }
        finally
        {
            if (isLocalContext)
                _contextAccessor.Clear();
        }
    }

    private static string ResolveBaseUrl(string? configuredBaseUrl)
    {
        var baseUrl = string.IsNullOrWhiteSpace(configuredBaseUrl) ? DefaultBaseUrl : configuredBaseUrl.Trim();
        return baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/";
    }

    // Çiçeksepeti entegratörü User-Agent'tan tanır: kendi yazılımında "SatıcıId", entegratörle "SatıcıId-EntegratörAdı".
    private static string? BuildUserAgent(string? sellerId, string? integratorName)
    {
        if (string.IsNullOrWhiteSpace(sellerId))
            return null;

        return string.IsNullOrWhiteSpace(integratorName)
            ? sellerId.Trim()
            : $"{sellerId.Trim()}-{integratorName.Trim()}";
    }

    // ══════════════════════════════════════════════════════════════
    // Doğrulama
    // ══════════════════════════════════════════════════════════════

    private static void ValidatePriceAndStockItem(CicekSepetiPriceAndStockItem item)
    {
        if (string.IsNullOrWhiteSpace(item.StockCode))
            throw AppErrors.CicekSepetiInvalidRequest("Her kalemde stockCode zorunludur.");

        var stockCode = item.StockCode.Trim();

        if (item.StockQuantity is null && item.SalesPrice is null)
            throw AppErrors.CicekSepetiInvalidRequest($"'{stockCode}' için stockQuantity veya salesPrice alanlarından en az biri verilmelidir.");

        if (item.ListPrice.HasValue && item.SalesPrice is null)
            throw AppErrors.CicekSepetiInvalidRequest($"'{stockCode}' için listPrice tek başına güncellenemez; salesPrice ile birlikte gönderilmelidir.");

        if (item.StockQuantity is < 0)
            throw AppErrors.CicekSepetiInvalidRequest($"'{stockCode}' için stockQuantity negatif olamaz.");

        if (item.SalesPrice is <= 0 || item.ListPrice is <= 0)
            throw AppErrors.CicekSepetiInvalidRequest($"'{stockCode}' için fiyatlar 0'dan büyük olmalıdır.");

        if (item.ListPrice.HasValue && item.ListPrice < item.SalesPrice)
            throw AppErrors.CicekSepetiInvalidRequest($"'{stockCode}' için listPrice, salesPrice değerinden küçük olamaz.");
    }

    /// <summary>
    /// BranchActionId'ye göre alan zorunluluklarını uygular (Çiçeksepeti dokümanındaki 1-4 kuralları).
    /// </summary>
    private static void ValidateQuestionAction(CicekSepetiAnswerQuestionRequest request)
    {
        var hasAnswer = !string.IsNullOrWhiteSpace(request.Answer);
        var hasDetail = request.BranchActionDetailId is > 0;
        var hasDescription = !string.IsNullOrWhiteSpace(request.BranchDescription);

        var error = request.BranchActionId switch
        {
            1 when !hasAnswer => "branchActionId=1 (Soru ve Cevabı Yayınla) için answer zorunludur.",
            1 when hasDetail || hasDescription => "branchActionId=1 için branchActionDetailId ve branchDescription boş olmalıdır.",
            2 when !hasAnswer || !hasDetail => "branchActionId=2 (Cevabı Sadece Müşteriye Gönder) için answer ve branchActionDetailId zorunludur.",
            2 when hasDescription => "branchActionId=2 için branchDescription boş olmalıdır.",
            3 when !hasDescription => "branchActionId=3 (Uygunsuz İçerik) için branchDescription zorunludur.",
            3 when hasAnswer || hasDetail => "branchActionId=3 için answer ve branchActionDetailId boş olmalıdır.",
            4 when hasAnswer || hasDetail || hasDescription => "branchActionId=4 (Başka Satıcıya Ait Soru) için answer, branchActionDetailId ve branchDescription boş olmalıdır.",
            1 or 2 or 3 or 4 => null,
            _ => "branchActionId zorunludur: 1 Soru ve Cevabı Yayınla, 2 Cevabı Sadece Müşteriye Gönder, 3 Uygunsuz İçerik, 4 Başka Satıcıya Ait Soru."
        };

        if (error is not null)
            throw AppErrors.CicekSepetiInvalidRequest(error);
    }

    private static void ValidateDateRange(DateTime? startDate, DateTime? endDate, TimeSpan maxRange, string startName, string endName)
    {
        if (!startDate.HasValue || !endDate.HasValue)
            return;

        if (startDate > endDate)
            throw AppErrors.CicekSepetiInvalidRequest($"{startName}, {endName} değerinden büyük olamaz.");

        if (endDate.Value - startDate.Value > maxRange)
            throw AppErrors.CicekSepetiInvalidRequest($"{startName} ile {endName} arası en fazla {maxRange.TotalDays:0} gün olabilir.");
    }

    private static string RequireText(string? value, string fieldName)
        => string.IsNullOrWhiteSpace(value) ? throw AppErrors.CicekSepetiInvalidRequest($"{fieldName} zorunludur.") : value.Trim();

    private static bool IsHttpUrl(string value)
        => Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    // ══════════════════════════════════════════════════════════════
    // Ortak yardımcılar
    // ══════════════════════════════════════════════════════════════

    private static void AddIfNotEmpty(List<string> parameters, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parameters.Add($"{key}={Uri.EscapeDataString(value.Trim())}");
    }

    private static void AddIfPresent(List<string> parameters, string key, long? value)
    {
        if (value.HasValue)
            parameters.Add($"{key}={value.Value}");
    }

    private static void AddIfPresent(List<string> parameters, string key, bool? value)
    {
        if (value.HasValue)
            parameters.Add($"{key}={(value.Value ? "true" : "false")}");
    }

    private static long? ToUnixTimeMilliseconds(DateTime? dateTime)
        => dateTime.HasValue ? new DateTimeOffset(dateTime.Value.ToUniversalTime()).ToUnixTimeMilliseconds() : null;

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static JsonElement? TryParseJson(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        try
        {
            using var document = JsonDocument.Parse(content);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
