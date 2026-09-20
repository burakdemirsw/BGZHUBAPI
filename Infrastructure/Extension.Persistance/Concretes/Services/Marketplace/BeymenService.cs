using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// Beymen sipariş okuma ve müşteri soru-cevap operasyonları.
/// </summary>
public class BeymenService : IBeymenService
{
    private const string ProviderCode = "beymen";
    private const string OrdersToolName = "beymen_get_orders";
    private const string CustomersToolName = "beymen_get_customers";
    private const string CustomerQuestionsToolName = "beymen_get_customer_questions";
    private const string AnswerCustomerQuestionToolName = "beymen_answer_customer_question";
    private const string ReportQuestionIssueToolName = "beymen_report_question_issue";
    private const string DefaultBaseUrl = "https://partner-api.beymen.com/";
    private const string EmptySuccessJson = """{"success":true}""";
    // Beymen tarih filtreleri gün hassasiyetinde çalışır; siparişlerde doğrulanan biçim sorularda da kullanılır.
    private const string DateFilterFormat = "yyyy-MM-dd";
    private const int CustomerScanPageSize = 100;
    private const int MaxCustomerScanRequests = 40;
    private const int MaxQuestionPageSize = 100;
    private static readonly TimeSpan DefaultCustomerScanRange = TimeSpan.FromDays(30);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<BeymenService> _logger;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;

    public BeymenService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<BeymenService> logger,
        IExtensionRequestLogContextAccessor contextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
        _contextAccessor = contextAccessor;
    }

    /// <summary>
    /// Tek bir Beymen çağrısının tanımı: base URL'den sonraki yol, HTTP metodu ve varsa JSON gövde.
    /// </summary>
    private sealed record ApiRequest(string Path, HttpMethod Method, string? JsonBody = null)
    {
        public static ApiRequest Get(string path) => new(path, HttpMethod.Get);

        public static ApiRequest WithJsonBody(HttpMethod method, string path, string jsonBody) => new(path, method, jsonBody);
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Beymen siparişlerini API üzerinden getirir.
    /// </summary>
    public Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, BeymenOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ExecuteWithLogContextAsync(companyId, ApiRequest.Get(BuildOrdersPath(query)), OrdersToolName, TryResolveOrderCount, cancellationToken);
    }

    /// <summary>
    /// Beymen'de müşteri listeleme API'si olmadığından siparişler taranır ve ad veya telefon ile eşleşen kayıtlar
    /// profil olarak gruplanır. Beymen tarih filtresi gün hassasiyetinde olduğu için aralık tek pencere olarak okunur.
    /// </summary>
    public async Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, BeymenCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!MarketplaceCustomerAggregator.HasAnyFilter(null, null, query.Name, query.Phone))
            throw AppErrors.MarketplaceCustomerFilterRequired;

        var (startDate, endDate) = MarketplaceCustomerAggregator.ResolveDateRange(query.StartDate, query.EndDate, DefaultCustomerScanRange);
        var maxRequests = MarketplaceCustomerAggregator.ClampMaxRequests(query.MaxRequests, MaxCustomerScanRequests);

        var isLocalContext = _contextAccessor.Current == null;
        if (isLocalContext)
            _contextAccessor.Set(companyId, ProviderCode, CustomersToolName);

        try
        {
            return await MarketplaceCustomerAggregator.ScanAsync(
                ProviderCode,
                startDate,
                endDate,
                TimeSpan.MaxValue,
                maxRequests,
                null,
                null,
                query.Name,
                query.Phone,
                async (windowStart, windowEnd, page, ct) =>
                {
                    var orderQuery = new BeymenOrderQuery(StartDate: windowStart, EndDate: windowEnd, Page: page, Size: CustomerScanPageSize);
                    var result = await GetOrdersAsync(companyId, orderQuery, ct);
                    if (!result.Success)
                        throw new InvalidOperationException(result.ErrorMessage ?? "Beymen sipariş listesi alınamadı.");

                    var response = TryDeserialize<BeymenOrderResponse>(result.DataJson);
                    var orders = response?.Items ?? [];
                    var hasNextPage = orders.Count >= CustomerScanPageSize
                        && int.TryParse(response?.PageCount, out var pageCount)
                        && page + 1 < pageCount;

                    return new MarketplaceCustomerPageResult(orders.Select(ToCustomerFact).ToList(), hasNextPage);
                },
                cancellationToken);
        }
        finally
        {
            if (isLocalContext)
                _contextAccessor.Clear();
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Müşteri soruları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Beymen müşteri sorularını GET /questions/filter ile listeler.
    /// </summary>
    public Task<MarketplaceToolResult> GetCustomerQuestionsAsync(Guid companyId, BeymenQuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (status, validationError) = ValidateQuestionQuery(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, CustomerQuestionsToolName, validationError));

        return ExecuteWithLogContextAsync(companyId, ApiRequest.Get(BuildQuestionsPath(query, status)), CustomerQuestionsToolName, TryResolveQuestionCount, cancellationToken);
    }

    /// <summary>
    /// Beymen müşteri sorusunu POST /questions/{id}/answer ile yanıtlar. Başarıda Beymen gövdesiz 200 döner.
    /// </summary>
    public Task<MarketplaceToolResult> AnswerCustomerQuestionAsync(Guid companyId, BeymenAnswerQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidateQuestionId(request.QuestionId) ?? ValidateRequiredText(request.Answer, "answer");
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, AnswerCustomerQuestionToolName, validationError));

        var path = $"questions/{request.QuestionId!.Value}/answer";
        var body = JsonSerializer.Serialize(new { answer = request.Answer!.Trim() });

        return ExecuteWithLogContextAsync(companyId, ApiRequest.WithJsonBody(HttpMethod.Post, path, body), AnswerCustomerQuestionToolName, _ => 1, cancellationToken);
    }

    /// <summary>
    /// Beymen müşteri sorusu için POST /questions/{id}/report-issue ile sorun bildirir. Başarıda Beymen gövdesiz 200 döner.
    /// </summary>
    public Task<MarketplaceToolResult> ReportQuestionIssueAsync(Guid companyId, BeymenReportQuestionIssueRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidateQuestionId(request.QuestionId) ?? ValidateRequiredText(request.ReportReason, "reportReason");
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ReportQuestionIssueToolName, validationError));

        var path = $"questions/{request.QuestionId!.Value}/report-issue";
        var body = JsonSerializer.Serialize(new { reportReason = request.ReportReason!.Trim() });

        return ExecuteWithLogContextAsync(companyId, ApiRequest.WithJsonBody(HttpMethod.Post, path, body), ReportQuestionIssueToolName, _ => 1, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // HTTP çalıştırma
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Router dışından (ör. controller) gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteWithLogContextAsync(
        Guid companyId,
        ApiRequest request,
        string toolName,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        var isLocalContext = false;
        if (_contextAccessor.Current == null)
        {
            _contextAccessor.Set(companyId, ProviderCode, toolName);
            isLocalContext = true;
        }

        try
        {
            return await ExecuteApiRequestAsync(companyId, request, toolName, countResolver, cancellationToken);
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
    /// Tüm Beymen HTTP isteklerini ve yanıt sarmalamasını üstlenen tek merkezi metot.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteApiRequestAsync(
        Guid companyId,
        ApiRequest request,
        string toolName,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var clientId = credentials.Require("api_key");
            var clientSecret = credentials.Require("api_secret");
            var baseUrl = ResolveBaseUrl(credentials.Get("siteurl"));

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
            var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);

            using var httpRequest = new HttpRequestMessage(request.Method, baseUrl + request.Path);
            if (request.JsonBody is not null)
                httpRequest.Content = new StringContent(request.JsonBody, Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(httpRequest, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Beymen API hata: {(int)response.StatusCode} - {content}");

            var data = string.IsNullOrWhiteSpace(content) ? EmptySuccessJson : content;
            return MarketplaceToolResult.Ok(ProviderCode, toolName, data, countResolver(data));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Beymen isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    private static string ResolveBaseUrl(string? configuredBaseUrl)
    {
        var baseUrl = string.IsNullOrWhiteSpace(configuredBaseUrl) ? DefaultBaseUrl : configuredBaseUrl.Trim();
        return baseUrl.EndsWith("/", StringComparison.Ordinal) ? baseUrl : baseUrl + "/";
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş yardımcıları
    // ══════════════════════════════════════════════════════════════

    // Beymen siparişlerinde müşteri ID ve e-posta bulunmaz; gruplama telefon, yoksa ad üzerinden yapılır.
    private static MarketplaceCustomerOrderFact ToCustomerFact(BeymenOrder order)
    {
        var address = order.ShipmentAddress;

        return new MarketplaceCustomerOrderFact(
            null,
            string.IsNullOrWhiteSpace(order.CustomerName) ? address?.CustomerName : order.CustomerName,
            null,
            string.IsNullOrWhiteSpace(order.CustomerPhoneNumber) ? address?.Phone : order.CustomerPhoneNumber,
            order.OrderNumber,
            order.OrderDate,
            order.TotalAmount,
            null,
            address is null
                ? null
                : new MarketplaceCustomerAddress(address.CustomerName, address.Address, address.City, address.District, address.Postcode, address.Phone));
    }

    private static string BuildOrdersPath(BeymenOrderQuery query)
    {
        var parameters = new List<string>
        {
            $"size={query.Size}",
            $"page={query.Page}"
        };

        AddIfNotEmpty(parameters, "orderNumber", query.OrderNumber);
        AddIfNotEmpty(parameters, "shipmentStatus", query.ShipmentStatus);
        AddDateIfPresent(parameters, "startDate", query.StartDate);
        AddDateIfPresent(parameters, "endDate", query.EndDate);

        return $"orders?{string.Join("&", parameters)}";
    }

    // ══════════════════════════════════════════════════════════════
    // Müşteri sorusu yardımcıları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sorgu parametrelerini doğrular ve status metnini Beymen'in beklediği sayısal değere çevirir.
    /// </summary>
    private static (int? Status, string? Error) ValidateQuestionQuery(BeymenQuestionQuery query)
    {
        if (query.Page < 0)
            return (null, "page 0 veya daha büyük olmalıdır.");

        if (query.Size is < 1 or > MaxQuestionPageSize)
            return (null, $"size 1 ile {MaxQuestionPageSize} arasında olmalıdır.");

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            return (null, "StartDate, EndDate değerinden büyük olamaz.");

        if (!TryResolveQuestionStatus(query.Status, out var status))
        {
            var allowed = string.Join(", ", Enum.GetNames<BeymenQuestionStatus>());
            return (null, $"status geçersiz. Geçerli değerler: {allowed} veya 0-5 arası sayısal karşılığı.");
        }

        return (status, null);
    }

    // Beymen status'u sayısal bekler; kullanıcı/LLM enum adını da gönderebildiği için ikisi de kabul edilir.
    private static bool TryResolveQuestionStatus(string? rawStatus, out int? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(rawStatus))
            return true;

        if (!Enum.TryParse<BeymenQuestionStatus>(rawStatus.Trim(), ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            return false;

        status = (int)parsed;
        return true;
    }

    private static string BuildQuestionsPath(BeymenQuestionQuery query, int? status)
    {
        var parameters = new List<string>
        {
            $"size={query.Size}",
            $"page={query.Page}"
        };

        AddIfNotEmpty(parameters, "productName", query.ProductName);
        AddIfNotEmpty(parameters, "modelCode", query.ModelCode);
        AddIfNotEmpty(parameters, "color", query.Color);
        AddIfNotEmpty(parameters, "brandName", query.BrandName);

        if (status.HasValue)
            parameters.Add($"status={status.Value}");

        AddDateIfPresent(parameters, "startDate", query.StartDate);
        AddDateIfPresent(parameters, "endDate", query.EndDate);

        return $"questions/filter?{string.Join("&", parameters)}";
    }

    private static string? ValidateQuestionId(long? questionId)
        => questionId is null or <= 0 ? "questionId zorunludur ve 0'dan büyük olmalıdır." : null;

    private static string? ValidateRequiredText(string? value, string fieldName)
        => string.IsNullOrWhiteSpace(value) ? $"{fieldName} zorunludur." : null;

    // ══════════════════════════════════════════════════════════════
    // Ortak yardımcılar
    // ══════════════════════════════════════════════════════════════

    private static void AddIfNotEmpty(List<string> parameters, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parameters.Add($"{key}={Uri.EscapeDataString(value.Trim())}");
    }

    private static void AddDateIfPresent(List<string> parameters, string key, DateTime? value)
    {
        if (value.HasValue)
            parameters.Add($"{key}={Uri.EscapeDataString(value.Value.ToString(DateFilterFormat))}");
    }

    private static int? TryResolveOrderCount(string json)
        => TryDeserialize<BeymenOrderResponse>(json)?.Items.Count;

    private static int? TryResolveQuestionCount(string json)
        => TryDeserialize<BeymenQuestionResponse>(json)?.Items.Count;

    private static T? TryDeserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }
}
