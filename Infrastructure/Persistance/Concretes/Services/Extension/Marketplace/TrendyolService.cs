using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Trendyol sipariş, ürün, müşteri sorusu ve iade operasyonları.
/// Okuma çağrılarının yanında soru cevaplama ve iade onaylama gibi yazma çağrılarını da kapsar.
/// </summary>
public class TrendyolService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    ILogger<TrendyolService> logger) : ITrendyolService
{
    private const string ProviderCode = "trendyol";
    private const string OrderModule = "order";
    private const string ProductModule = "product";
    private const string QnaModule = "qna";
    private const string ProductsInventoryToolName = "trendyol_get_products_inventory";
    private const string ProductBaseToolName = "trendyol_get_product_by_barcode";
    private const string CustomerQuestionsToolName = "trendyol_get_customer_questions";
    private const string AnswerCustomerQuestionToolName = "trendyol_answer_customer_question";
    private const string ClaimsToolName = "trendyol_get_claims";
    private const string ApproveClaimItemsToolName = "trendyol_approve_claim_items";
    private const int MaxInventoryPageSize = 100;
    private const string CustomersToolName = "trendyol_get_customers";

    // Trendyol sipariş listesinde startDate-endDate aralığı en fazla 2 hafta olabilir.
    private static readonly TimeSpan MaxOrderWindow = TimeSpan.FromDays(14);
    private const int CustomerScanPageSize = 200;
    private const int MaxCustomerScanRequests = 40;
    private const int MaxQuestionPageSize = 50;
    private const int MaxQuestionDateRangeDays = 14;
    private const int MaxClaimPageSize = 50;
    private const int MinAnswerLength = 10;
    private const int MaxAnswerLength = 2000;

    // Trendyol yazma endpoint'leri başarıda boş gövde döner; modele ve arayüze okunabilir bir sonuç vermek için kullanılır.
    private const string EmptySuccessJson = """{"success":true}""";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    // Trendyol enum parametreleri büyük/küçük harfe duyarlıdır; gelen değer bu listelerdeki yazıma çevrilir.
    private static readonly string[] QuestionStatuses = ["WAITING_FOR_ANSWER", "ANSWERED", "REPORTED", "REJECTED", "UNANSWERED"];
    private static readonly string[] QuestionOrderByFields = ["CreatedDate", "LastModifiedDate"];
    private static readonly string[] SortDirections = ["ASC", "DESC"];
    private static readonly string[] ClaimItemStatuses = ["Created", "WaitingInAction", "Accepted", "Cancelled", "Rejected", "Unresolved", "InAnalysis", "WaitingFraudCheck"];

    // ══════════════════════════════════════════════════════════════
    // Sipariş
    // ══════════════════════════════════════════════════════════════

    public Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (toolName, path, validationError) = ResolveRequestParameters(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, toolName, validationError));

        return ExecuteWithLogContextAsync(companyId, ApiRequest.Get(OrderModule, path), toolName, TryResolveOrderCount, cancellationToken);
    }

    public Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(StartDate: startDate, EndDate: endDate, Page: page, Size: size, Status: status), cancellationToken);

    public Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(OrderNumber: orderNumber), cancellationToken);

    public Task<MarketplaceToolResult> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(PackageNumber: packageNumber), cancellationToken);

    // ══════════════════════════════════════════════════════════════
    // Ürün
    // ══════════════════════════════════════════════════════════════

    public Task<MarketplaceToolResult> GetProductsInventoryAndPriceAsync(Guid companyId, TrendyolProductInventoryQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidateInventoryQuery(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ProductsInventoryToolName, validationError));

        return ExecuteWithLogContextAsync(companyId, ApiRequest.Get(ProductModule, BuildInventoryPath(query)), ProductsInventoryToolName, TryResolveInventoryCount, cancellationToken);
    }

    public Task<MarketplaceToolResult> GetProductBaseByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ProductBaseToolName, "barcode zorunludur."));

        var path = $"/product/{Uri.EscapeDataString(barcode.Trim())}";
        return ExecuteWithLogContextAsync(companyId, ApiRequest.Get(ProductModule, path), ProductBaseToolName, _ => 1, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Müşteri soruları
    // ══════════════════════════════════════════════════════════════

    public Task<MarketplaceToolResult> GetCustomerQuestionsAsync(Guid companyId, TrendyolQuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidateQuestionQuery(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, CustomerQuestionsToolName, validationError));

        return ExecuteWithLogContextAsync(companyId, ApiRequest.Get(QnaModule, BuildQuestionsPath(query)), CustomerQuestionsToolName, TryResolveQuestionCount, cancellationToken);
    }

    public Task<MarketplaceToolResult> AnswerCustomerQuestionAsync(Guid companyId, TrendyolAnswerQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidateAnswerRequest(request);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, AnswerCustomerQuestionToolName, validationError));

        var path = $"/questions/{request.QuestionId!.Value}/answers";
        var body = JsonSerializer.Serialize(new { text = request.Text!.Trim() });

        return ExecuteWithLogContextAsync(companyId, ApiRequest.WithJsonBody(HttpMethod.Post, QnaModule, path, body), AnswerCustomerQuestionToolName, _ => 1, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // İade (claim)
    // ══════════════════════════════════════════════════════════════

    public Task<MarketplaceToolResult> GetClaimsAsync(Guid companyId, TrendyolClaimQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidateClaimQuery(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ClaimsToolName, validationError));

        return ExecuteWithLogContextAsync(companyId, ApiRequest.Get(OrderModule, BuildClaimsPath(query)), ClaimsToolName, TryResolveClaimCount, cancellationToken);
    }

    public Task<MarketplaceToolResult> ApproveClaimItemsAsync(Guid companyId, TrendyolApproveClaimItemsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidateApproveClaimRequest(request);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ApproveClaimItemsToolName, validationError));

        var claimLineItemIds = request.ClaimLineItemIds!.Select(id => id.Trim()).ToList();
        var path = $"/claims/{Uri.EscapeDataString(request.ClaimId!.Trim())}/items/approve";

        // Trendyol sözleşmesi boş olsa bile params nesnesini zorunlu tutar.
        var body = JsonSerializer.Serialize(new { claimLineItemIdList = claimLineItemIds, @params = new { } });

        return ExecuteWithLogContextAsync(companyId, ApiRequest.WithJsonBody(HttpMethod.Put, OrderModule, path, body), ApproveClaimItemsToolName, _ => claimLineItemIds.Count, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Ortak istek altyapısı
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Tek bir Trendyol çağrısının tanımı: API modülü, seller segmentinden sonraki yol, HTTP metodu ve varsa JSON gövde.
    /// </summary>
    private sealed record ApiRequest(string Module, string Path, HttpMethod Method, string? JsonBody = null)
    {
        public static ApiRequest Get(string module, string path) => new(module, path, HttpMethod.Get);

        public static ApiRequest WithJsonBody(HttpMethod method, string module, string path, string jsonBody) => new(module, path, method, jsonBody);
    }

    /// <summary>
    /// Trendyol'da müşteri listeleme API'si olmadığından siparişler 2 haftalık pencerelerle taranır ve
    /// müşteri ID, e-posta, ad veya telefon ile eşleşen kayıtlar profil olarak gruplanır.
    /// </summary>
    public async Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, TrendyolCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!MarketplaceCustomerAggregator.HasAnyFilter(query.CustomerId, query.Email, query.Name, query.Phone))
            throw AppErrors.MarketplaceCustomerFilterRequired;

        var (startDate, endDate) = MarketplaceCustomerAggregator.ResolveDateRange(query.StartDate, query.EndDate, MaxOrderWindow);
        var maxRequests = MarketplaceCustomerAggregator.ClampMaxRequests(query.MaxRequests, MaxCustomerScanRequests);

        var isLocalContext = contextAccessor.Current == null;
        if (isLocalContext)
            contextAccessor.Set(companyId, ProviderCode, CustomersToolName);

        try
        {
            return await MarketplaceCustomerAggregator.ScanAsync(
                ProviderCode,
                startDate,
                endDate,
                MaxOrderWindow,
                maxRequests,
                query.CustomerId,
                query.Email,
                query.Name,
                query.Phone,
                async (windowStart, windowEnd, page, ct) =>
                {
                    var path = BuildOrdersPath(page, CustomerScanPageSize, null, null, windowStart, windowEnd);
                    var result = await ExecuteApiRequestAsync(companyId, ApiRequest.Get(OrderModule, path), CustomersToolName, TryResolveOrderCount, ct);
                    if (!result.Success)
                        throw new InvalidOperationException(result.ErrorMessage ?? "Trendyol sipariş listesi alınamadı.");

                    var response = TryDeserialize<TrendyolOrderResponse>(result.DataJson ?? string.Empty);
                    var orders = response?.Content ?? [];
                    var hasNextPage = orders.Count >= CustomerScanPageSize && page + 1 < (response?.TotalPages ?? 0);

                    return new MarketplaceCustomerPageResult(orders.Select(ToCustomerFact).ToList(), hasNextPage);
                },
                cancellationToken);
        }
        finally
        {
            if (isLocalContext)
                contextAccessor.Clear();
        }
    }

    private static MarketplaceCustomerOrderFact ToCustomerFact(TrendyolOrder order)
    {
        var address = order.ShipmentAddress;

        return new MarketplaceCustomerOrderFact(
            order.CustomerId?.ToString(CultureInfo.InvariantCulture),
            MarketplaceCustomerAggregator.JoinName(order.CustomerFirstName, order.CustomerLastName) ?? address?.FullName,
            order.CustomerEmail,
            address?.Phone,
            order.OrderNumber,
            MarketplaceCustomerAggregator.FromUnixMilliseconds(order.OrderDate),
            order.TotalPrice,
            order.CurrencyCode,
            address is null
                ? null
                : new MarketplaceCustomerAddress(address.FullName, address.FullAddress ?? address.Address1, address.City, address.District, address.PostalCode, address.Phone));
    }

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
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, toolName);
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
                contextAccessor.Clear();
            }
        }
    }

    /// <summary>
    /// Tüm HTTP isteklerini ve yanıt basımını üstlenen tek merkezi metot.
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
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var apiKey = credentials.Require("api_key");
            var apiSecret = credentials.Require("api_secret");
            var sellerId = credentials.Require("seller_id");

            using var client = httpClientFactory.CreateClient("extension-http-logger");
            var authHeader = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authHeader);
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"{sellerId}-SelfIntegration");

            var url = $"https://apigw.trendyol.com/integration/{request.Module}/sellers/{Uri.EscapeDataString(sellerId)}{request.Path}";
            using var httpRequest = new HttpRequestMessage(request.Method, url);
            if (request.JsonBody is not null)
                httpRequest.Content = new StringContent(request.JsonBody, Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(httpRequest, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Trendyol API hata: {(int)response.StatusCode} - {content}");

            var data = string.IsNullOrWhiteSpace(content) ? EmptySuccessJson : content;
            return MarketplaceToolResult.Ok(ProviderCode, toolName, data, countResolver(data));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Trendyol isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş yardımcıları
    // ══════════════════════════════════════════════════════════════

    private static (string ToolName, string Path, string? ValidationError) ResolveRequestParameters(TrendyolOrderQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.PackageNumber))
        {
            // Trendyol'da paket bazlı ayrı bir GET endpoint'i yok; paket numarası (shipmentPackageId) sipariş listesine filtre olarak verilir.
            var packageNumber = query.PackageNumber.Trim();
            if (!long.TryParse(packageNumber, out _))
                return ("trendyol_get_order_by_package_number", string.Empty, "packageNumber sayısal olmalıdır.");

            return ("trendyol_get_order_by_package_number", $"/orders?shipmentPackageIds={packageNumber}", null);
        }

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
        {
            return ("trendyol_get_order_by_order_number",
                    BuildOrdersPath(0, 50, query.OrderNumber.Trim(), null, null, null),
                    null);
        }

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
        {
            return ("trendyol_get_orders_by_date", string.Empty, "StartDate, EndDate değerinden büyük olamaz.");
        }

        var isDateSearch = query.StartDate.HasValue || query.EndDate.HasValue;
        var toolName = isDateSearch ? "trendyol_get_orders_by_date" : "trendyol_get_orders";

        var startDate = query.StartDate ?? (isDateSearch ? DateTime.UtcNow.AddDays(-1) : null);
        var endDate = query.EndDate ?? (isDateSearch ? DateTime.UtcNow : null);

        return (toolName, BuildOrdersPath(query.Page, query.Size, null, query.Status, startDate, endDate), null);
    }

    private static string BuildOrdersPath(int page, int size, string? orderNumber, string? status, DateTime? startDate, DateTime? endDate)
    {
        var parts = new List<string> { $"page={page}", $"size={size}" };

        AddIfNotEmpty(parts, "orderNumber", orderNumber);
        AddIfNotEmpty(parts, "status", status);
        AddDateIfPresent(parts, "startDate", startDate);
        AddDateIfPresent(parts, "endDate", endDate);

        return $"/orders?{string.Join("&", parts)}";
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün yardımcıları
    // ══════════════════════════════════════════════════════════════

    private static string? ValidateInventoryQuery(TrendyolProductInventoryQuery query)
    {
        // Filtresiz sorgu tüm kataloğu sayfalayarak döner; stok sorgusu her zaman belirli bir ürüne yöneliktir.
        if (string.IsNullOrWhiteSpace(query.Barcode) && string.IsNullOrWhiteSpace(query.ProductCode))
            return "barcode veya productCode zorunludur.";

        return ValidatePaging(query.Page, query.Size, MaxInventoryPageSize);
    }

    private static string BuildInventoryPath(TrendyolProductInventoryQuery query)
    {
        var parts = new List<string> { $"page={query.Page}", $"size={query.Size}" };

        AddIfNotEmpty(parts, "barcode", query.Barcode);
        AddIfNotEmpty(parts, "productMainId", query.ProductCode);

        return $"/products/approved/inventory-and-price?{string.Join("&", parts)}";
    }

    // ══════════════════════════════════════════════════════════════
    // Müşteri sorusu yardımcıları
    // ══════════════════════════════════════════════════════════════

    private static string? ValidateQuestionQuery(TrendyolQuestionQuery query)
    {
        var pagingError = ValidatePaging(query.Page, query.Size, MaxQuestionPageSize);
        if (pagingError is not null)
            return pagingError;

        if (query.StartDate.HasValue && query.EndDate.HasValue)
        {
            if (query.StartDate > query.EndDate)
                return "StartDate, EndDate değerinden büyük olamaz.";

            // Trendyol 14 günden geniş aralıkta endDate'i sessizce kırpar; eksik veri dönmek yerine hata veriyoruz.
            if (query.EndDate.Value - query.StartDate.Value > TimeSpan.FromDays(MaxQuestionDateRangeDays))
                return $"Tarih aralığı en fazla {MaxQuestionDateRangeDays} gün olabilir.";
        }

        return ValidateEnumValue(query.Status, QuestionStatuses, "status")
            ?? ValidateEnumValue(query.OrderByField, QuestionOrderByFields, "orderByField")
            ?? ValidateEnumValue(query.OrderByDirection, SortDirections, "orderByDirection");
    }

    private static string BuildQuestionsPath(TrendyolQuestionQuery query)
    {
        var parts = new List<string> { $"page={query.Page}", $"size={query.Size}" };

        AddIfNotEmpty(parts, "status", NormalizeEnumValue(query.Status, QuestionStatuses));
        AddIfNotEmpty(parts, "barcode", query.Barcode);
        AddIfNotEmpty(parts, "orderByField", NormalizeEnumValue(query.OrderByField, QuestionOrderByFields));
        AddIfNotEmpty(parts, "orderByDirection", NormalizeEnumValue(query.OrderByDirection, SortDirections));
        AddDateIfPresent(parts, "startDate", query.StartDate);
        AddDateIfPresent(parts, "endDate", query.EndDate);

        return $"/questions/filter?{string.Join("&", parts)}";
    }

    private static string? ValidateAnswerRequest(TrendyolAnswerQuestionRequest request)
    {
        if (request.QuestionId is null or <= 0)
            return "questionId zorunludur ve 0'dan büyük olmalıdır.";

        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text))
            return "text zorunludur.";

        if (text.Length is < MinAnswerLength or > MaxAnswerLength)
            return $"text {MinAnswerLength} ile {MaxAnswerLength} karakter arasında olmalıdır.";

        return null;
    }

    // ══════════════════════════════════════════════════════════════
    // İade yardımcıları
    // ══════════════════════════════════════════════════════════════

    private static string? ValidateClaimQuery(TrendyolClaimQuery query)
    {
        var pagingError = ValidatePaging(query.Page, query.Size, MaxClaimPageSize);
        if (pagingError is not null)
            return pagingError;

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            return "StartDate, EndDate değerinden büyük olamaz.";

        return ValidateEnumValue(query.ClaimItemStatus, ClaimItemStatuses, "claimItemStatus");
    }

    private static string BuildClaimsPath(TrendyolClaimQuery query)
    {
        var parts = new List<string> { $"page={query.Page}", $"size={query.Size}" };

        AddIfNotEmpty(parts, "claimIds", query.ClaimIds);
        AddIfNotEmpty(parts, "claimItemStatus", NormalizeEnumValue(query.ClaimItemStatus, ClaimItemStatuses));
        AddIfNotEmpty(parts, "orderNumber", query.OrderNumber);
        AddDateIfPresent(parts, "startDate", query.StartDate);
        AddDateIfPresent(parts, "endDate", query.EndDate);

        return $"/claims?{string.Join("&", parts)}";
    }

    private static string? ValidateApproveClaimRequest(TrendyolApproveClaimItemsRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ClaimId))
            return "claimId zorunludur.";

        if (request.ClaimLineItemIds is null || request.ClaimLineItemIds.Count == 0)
            return "claimLineItemIds en az bir kayıt içermelidir.";

        if (request.ClaimLineItemIds.Any(string.IsNullOrWhiteSpace))
            return "claimLineItemIds boş değer içeremez.";

        return null;
    }

    // ══════════════════════════════════════════════════════════════
    // Ortak yardımcılar
    // ══════════════════════════════════════════════════════════════

    private static string? ValidatePaging(int page, int size, int maxPageSize)
    {
        if (page < 0)
            return "page 0'dan küçük olamaz.";

        if (size < 1 || size > maxPageSize)
            return $"size 1 ile {maxPageSize} arasında olmalıdır.";

        return null;
    }

    /// <summary>
    /// Boş olmayan ancak izin verilen listede bulunmayan enum değeri için hata mesajı döner.
    /// </summary>
    private static string? ValidateEnumValue(string? value, string[] allowedValues, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || NormalizeEnumValue(value, allowedValues) is not null)
            return null;

        return $"{parameterName} geçersiz. İzin verilen değerler: {string.Join(", ", allowedValues)}.";
    }

    /// <summary>
    /// Enum değerini büyük/küçük harfe duyarsız eşleyip Trendyol'un beklediği yazımla döner; eşleşme yoksa null.
    /// </summary>
    private static string? NormalizeEnumValue(string? value, string[] allowedValues)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return allowedValues.FirstOrDefault(allowed => allowed.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    private static void AddIfNotEmpty(List<string> parts, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parts.Add($"{key}={Uri.EscapeDataString(value.Trim())}");
    }

    private static void AddDateIfPresent(List<string> parts, string key, DateTime? value)
    {
        if (value.HasValue)
            parts.Add($"{key}={ToUnixTimeMilliseconds(value.Value)}");
    }

    private static long ToUnixTimeMilliseconds(DateTime dateTime)
        => new DateTimeOffset(dateTime.ToUniversalTime()).ToUnixTimeMilliseconds();

    private static int? TryResolveOrderCount(string json)
        => TryDeserialize<TrendyolOrderResponse>(json)?.Content?.Count;

    private static int? TryResolveInventoryCount(string json)
        => TryDeserialize<TrendyolProductInventoryResponse>(json)?.Content?.Count;

    private static int? TryResolveQuestionCount(string json)
        => TryDeserialize<TrendyolQuestionResponse>(json)?.Content?.Count;

    private static int? TryResolveClaimCount(string json)
        => TryDeserialize<TrendyolClaimResponse>(json)?.Content?.Count;

    private static T? TryDeserialize<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;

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
