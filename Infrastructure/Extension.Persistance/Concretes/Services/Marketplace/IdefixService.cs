using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// İdefix ürün, stok/fiyat, sipariş (sevkiyat), fatura linki, iade, ürün sorusu ve sipariş sorusu operasyonları.
/// </summary>
public class IdefixService : IIdefixService
{
    private const string ProviderCode = IdefixToolNames.ProviderCode;
    // Canlıda PIM ve OMS aynı host'ta farklı ön ekle, test ortamında ayrı host'larda yaşar; bu yüzden iki adres ayrı ayardır.
    private const string DefaultPimBaseUrl = "https://merchantapi.idefix.com/pim";
    private const string DefaultOmsBaseUrl = "https://merchantapi.idefix.com/oms";
    private const string ApiKeyHeaderName = "X-API-KEY";
    private const string EmptySuccessJson = """{"success":true}""";
    private const string OmsDateFormat = "yyyy/MM/dd HH:mm:ss";
    private const string TurkeyTimeZoneId = "Europe/Istanbul";
    private const int MaxQuestionLimit = 50;

    private static readonly string[] OrderSortFields = ["id", "createAt", "updateAt"];
    private static readonly string[] SortDirections = ["desc", "asc"];
    private static readonly string[] QuestionSorts = ["newest", "oldest"];
    private static readonly string[] OrderQuestionStatuses = ["answered", "unanswered"];
    private static readonly string[] DeliveryTypes = ["regular", "same_day_shipping"];

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<IdefixService> _logger;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;

    public IdefixService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<IdefixService> logger,
        IExtensionRequestLogContextAccessor contextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
        _contextAccessor = contextAccessor;
    }

    /// <summary>
    /// İdefix'te iki ayrı servis grubu vardır: ürün/soru uçları PIM'de, sipariş/iade uçları OMS'dedir.
    /// </summary>
    private enum ApiModule
    {
        Pim,
        Oms
    }

    /// <summary>
    /// Tek bir İdefix çağrısının tanımı: modül, satıcı id'sinden sonraki yol şablonu ({vendorId} yer tutucusu), metot ve varsa gövde.
    /// </summary>
    private sealed record ApiRequest(ApiModule Module, string PathTemplate, HttpMethod Method, Dictionary<string, object>? Query = null, object? Body = null);

    // ══════════════════════════════════════════════════════════════
    // Ürün, stok & fiyat
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürün havuzundaki ürünleri GET pim/pool/{vendorId}/list ile listeler.
    /// </summary>
    public Task<MarketplaceToolResult> GetProductsAsync(Guid companyId, IdefixProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidatePaging(query.Page, query.Limit, null);
        if (validationError is not null)
            return FailAsync(IdefixToolNames.GetProducts, validationError);

        var parameters = CreatePagingParameters(query.Page, query.Limit);
        AddIfPresent(parameters, "barcode", query.Barcode?.Trim());
        AddIfPresent(parameters, "state", query.State?.Trim());

        var request = new ApiRequest(ApiModule.Pim, "pool/{vendorId}/list", HttpMethod.Get, parameters);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetProducts, json => TryResolveArrayLength(json, "products"), cancellationToken);
    }

    /// <summary>
    /// Stok ve fiyatı POST pim/catalog/{vendorId}/inventory-upload ile gönderir; İdefix işlemi kuyruğa alıp batchRequestId döner.
    /// </summary>
    public Task<MarketplaceToolResult> UploadInventoryAsync(Guid companyId, IdefixInventoryUploadRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        var validationError = ValidateInventoryItems(items);
        if (validationError is not null)
            return FailAsync(IdefixToolNames.UploadInventory, validationError);

        var body = new Dictionary<string, object> { ["items"] = items.Select(ToInventoryPayload).ToList() };
        var apiRequest = new ApiRequest(ApiModule.Pim, "catalog/{vendorId}/inventory-upload", HttpMethod.Post, Body: body);
        return ExecuteWithLogContextAsync(companyId, apiRequest, IdefixToolNames.UploadInventory, _ => items.Count, cancellationToken);
    }

    /// <summary>
    /// Stok ve fiyat gönderiminin sonucunu GET pim/catalog/{vendorId}/inventory-result/{batchRequestId} ile sorgular.
    /// </summary>
    public Task<MarketplaceToolResult> GetInventoryResultAsync(Guid companyId, IdefixInventoryResultQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.BatchRequestId))
            return FailAsync(IdefixToolNames.GetInventoryResult, "batchRequestId zorunludur.");

        var path = $"catalog/{{vendorId}}/inventory-result/{Uri.EscapeDataString(query.BatchRequestId.Trim())}";
        var request = new ApiRequest(ApiModule.Pim, path, HttpMethod.Get);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetInventoryResult, TryResolveItemCount, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş, fatura & iade
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sevkiyatları GET oms/{vendorId}/list ile listeler.
    /// </summary>
    public Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, IdefixOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidatePaging(query.Page, query.Limit, null)
            ?? ValidateDateRange(query.StartDate, query.EndDate)
            ?? ValidateAllowed(query.SortByField, "sortByField", OrderSortFields)
            ?? ValidateAllowed(query.SortDirection, "sortDirection", SortDirections);
        if (validationError is not null)
            return FailAsync(IdefixToolNames.GetOrders, validationError);

        var parameters = CreatePagingParameters(query.Page, query.Limit);
        AddIfPresent(parameters, "ids", NormalizeIdList(query.Ids));
        AddIfPresent(parameters, "orderNumber", query.OrderNumber?.Trim());
        AddIfPresent(parameters, "state", query.State?.Trim().ToLowerInvariant());
        AddIfPresent(parameters, "startDate", FormatOmsDate(query.StartDate));
        AddIfPresent(parameters, "endDate", FormatOmsDate(query.EndDate));
        AddIfPresent(parameters, "lastUpdatedAt", FormatOmsDate(query.LastUpdatedAt));
        AddIfPresent(parameters, "sortByField", MatchAllowed(query.SortByField, OrderSortFields));
        AddIfPresent(parameters, "sortDirection", query.SortDirection?.Trim().ToLowerInvariant());

        var request = new ApiRequest(ApiModule.Oms, "{vendorId}/list", HttpMethod.Get, parameters);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetOrders, TryResolveItemCount, cancellationToken);
    }

    /// <summary>
    /// Fatura linkini POST oms/{vendorId}/{shipmentId}/invoice-link ile sevkiyata iletir.
    /// </summary>
    public Task<MarketplaceToolResult> SendInvoiceLinkAsync(Guid companyId, IdefixInvoiceLinkRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidatePositiveId(request.ShipmentId, "shipmentId") ?? ValidateInvoiceLink(request.InvoiceLink);
        if (validationError is not null)
            return FailAsync(IdefixToolNames.SendInvoiceLink, validationError);

        var body = new Dictionary<string, object> { ["invoiceLink"] = request.InvoiceLink!.Trim() };
        var apiRequest = new ApiRequest(ApiModule.Oms, $"{{vendorId}}/{request.ShipmentId!.Value}/invoice-link", HttpMethod.Post, Body: body);
        return ExecuteWithLogContextAsync(companyId, apiRequest, IdefixToolNames.SendInvoiceLink, _ => 1, cancellationToken);
    }

    /// <summary>
    /// İadeleri GET oms/{vendorId}/claim-list ile listeler.
    /// </summary>
    public Task<MarketplaceToolResult> GetClaimsAsync(Guid companyId, IdefixClaimQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidatePaging(query.Page, query.Limit, null) ?? ValidateDateRange(query.StartDate, query.EndDate);
        if (validationError is not null)
            return FailAsync(IdefixToolNames.GetClaims, validationError);

        var parameters = CreatePagingParameters(query.Page, query.Limit);
        AddIfPresent(parameters, "ids", NormalizeIdList(query.Ids));
        AddIfPresent(parameters, "orderNumber", query.OrderNumber?.Trim());
        AddIfPresent(parameters, "claimReason", query.ClaimReason);
        AddIfPresent(parameters, "startDate", FormatOmsDate(query.StartDate));
        AddIfPresent(parameters, "endDate", FormatOmsDate(query.EndDate));
        AddIfPresent(parameters, "lastUpdatedAt", FormatOmsDate(query.LastUpdatedAt));

        var request = new ApiRequest(ApiModule.Oms, "{vendorId}/claim-list", HttpMethod.Get, parameters);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetClaims, TryResolveItemCount, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün soruları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürün sorularını GET pim/vendor/{vendorId}/question/filter ile listeler.
    /// </summary>
    public Task<MarketplaceToolResult> GetCustomerQuestionsAsync(Guid companyId, IdefixQuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidatePaging(query.Page, query.Limit, MaxQuestionLimit)
            ?? ValidateDateRange(query.StartDate, query.EndDate)
            ?? ValidateAllowed(query.Sort, "sort", QuestionSorts);
        if (validationError is not null)
            return FailAsync(IdefixToolNames.GetCustomerQuestions, validationError);

        var parameters = CreatePagingParameters(query.Page, query.Limit);
        AddIfPresent(parameters, "barcode", query.Barcode?.Trim());
        AddIfPresent(parameters, "startDate", ToUnixMilliseconds(query.StartDate));
        AddIfPresent(parameters, "endDate", ToUnixMilliseconds(query.EndDate));
        AddIfPresent(parameters, "sort", query.Sort?.Trim().ToLowerInvariant());

        var request = new ApiRequest(ApiModule.Pim, "vendor/{vendorId}/question/filter", HttpMethod.Get, parameters);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetCustomerQuestions, TryResolveItemCount, cancellationToken);
    }

    /// <summary>
    /// Ürün sorusunu GET pim/vendor/{vendorId}/question/{questionId} ile getirir.
    /// </summary>
    public Task<MarketplaceToolResult> GetCustomerQuestionAsync(Guid companyId, IdefixQuestionIdQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidatePositiveId(query.QuestionId, "questionId");
        if (validationError is not null)
            return FailAsync(IdefixToolNames.GetCustomerQuestion, validationError);

        var request = new ApiRequest(ApiModule.Pim, $"vendor/{{vendorId}}/question/{query.QuestionId!.Value}", HttpMethod.Get);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetCustomerQuestion, TryResolveItemCount, cancellationToken);
    }

    /// <summary>
    /// Ürün sorusunu POST pim/vendor/{vendorId}/question/{questionId}/answer ile yanıtlar.
    /// </summary>
    public Task<MarketplaceToolResult> AnswerCustomerQuestionAsync(Guid companyId, IdefixAnswerQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidatePositiveId(request.QuestionId, "questionId") ?? ValidateRequiredText(request.Answer, "answer");
        if (validationError is not null)
            return FailAsync(IdefixToolNames.AnswerCustomerQuestion, validationError);

        var body = new Dictionary<string, object> { ["answer_body"] = request.Answer!.Trim() };
        var apiRequest = new ApiRequest(ApiModule.Pim, $"vendor/{{vendorId}}/question/{request.QuestionId!.Value}/answer", HttpMethod.Post, Body: body);
        return ExecuteWithLogContextAsync(companyId, apiRequest, IdefixToolNames.AnswerCustomerQuestion, _ => 1, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş soruları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sipariş sorularını GET pim/vendor/{vendorId}/order-question/filter ile listeler.
    /// </summary>
    public Task<MarketplaceToolResult> GetOrderQuestionsAsync(Guid companyId, IdefixOrderQuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidatePaging(query.Page, query.Limit, null)
            ?? ValidateDateRange(query.StartDate, query.EndDate)
            ?? ValidateAllowed(query.Sort, "sort", QuestionSorts)
            ?? ValidateAllowed(query.Status, "status", OrderQuestionStatuses);
        if (validationError is not null)
            return FailAsync(IdefixToolNames.GetOrderQuestions, validationError);

        var parameters = CreatePagingParameters(query.Page, query.Limit);
        AddIfPresent(parameters, "orderNumber", query.OrderNumber?.Trim());
        AddIfPresent(parameters, "shipmentId", query.ShipmentId);
        AddIfPresent(parameters, "status", query.Status?.Trim().ToLowerInvariant());
        AddIfPresent(parameters, "startDate", ToUnixMilliseconds(query.StartDate));
        AddIfPresent(parameters, "endDate", ToUnixMilliseconds(query.EndDate));
        AddIfPresent(parameters, "sort", query.Sort?.Trim().ToLowerInvariant());

        var request = new ApiRequest(ApiModule.Pim, "vendor/{vendorId}/order-question/filter", HttpMethod.Get, parameters);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetOrderQuestions, TryResolveItemCount, cancellationToken);
    }

    /// <summary>
    /// Sipariş sorusunu GET pim/vendor/{vendorId}/order-question/{questionId} ile getirir.
    /// </summary>
    public Task<MarketplaceToolResult> GetOrderQuestionAsync(Guid companyId, IdefixQuestionIdQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidatePositiveId(query.QuestionId, "questionId");
        if (validationError is not null)
            return FailAsync(IdefixToolNames.GetOrderQuestion, validationError);

        var request = new ApiRequest(ApiModule.Pim, $"vendor/{{vendorId}}/order-question/{query.QuestionId!.Value}", HttpMethod.Get);
        return ExecuteWithLogContextAsync(companyId, request, IdefixToolNames.GetOrderQuestion, TryResolveItemCount, cancellationToken);
    }

    /// <summary>
    /// Sipariş sorusunu POST pim/vendor/{vendorId}/order-question/{questionId}/answer ile yanıtlar.
    /// </summary>
    public Task<MarketplaceToolResult> AnswerOrderQuestionAsync(Guid companyId, IdefixAnswerOrderQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidatePositiveId(request.QuestionId, "questionId") ?? ValidateRequiredText(request.Answer, "answer");
        if (validationError is not null)
            return FailAsync(IdefixToolNames.AnswerOrderQuestion, validationError);

        var body = new Dictionary<string, object>
        {
            ["answer_body"] = request.Answer!.Trim(),
            ["type"] = request.Type
        };
        var apiRequest = new ApiRequest(ApiModule.Pim, $"vendor/{{vendorId}}/order-question/{request.QuestionId!.Value}/answer", HttpMethod.Post, Body: body);
        return ExecuteWithLogContextAsync(companyId, apiRequest, IdefixToolNames.AnswerOrderQuestion, _ => 1, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // HTTP çalıştırma
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Router dışından (ör. controller) gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// Router zaten bağlam açtıysa onunkini korur.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteWithLogContextAsync(
        Guid companyId,
        ApiRequest request,
        string toolName,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        var isLocalContext = _contextAccessor.Current == null;
        if (isLocalContext)
            _contextAccessor.Set(companyId, ProviderCode, toolName);

        try
        {
            return await ExecuteApiRequestAsync(companyId, request, toolName, countResolver, cancellationToken);
        }
        finally
        {
            if (isLocalContext)
                _contextAccessor.Clear();
        }
    }

    /// <summary>
    /// Tüm İdefix HTTP isteklerini ve yanıt sarmalamasını üstlenen tek merkezi metot.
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
            var vendorId = credentials.Require("vendor_id");
            var apiKey = credentials.Require("api_key");
            var apiSecret = credentials.Require("api_secret");
            var baseUrl = request.Module == ApiModule.Pim
                ? ResolveBaseUrl(credentials.Get("pim_base_url"), DefaultPimBaseUrl)
                : ResolveBaseUrl(credentials.Get("oms_base_url"), DefaultOmsBaseUrl);

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
            // İdefix Basic şeması kullanmaz: base64(apiKey:apiSecret) değeri X-API-KEY header'ında gönderilir.
            var vendorToken = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));
            client.DefaultRequestHeaders.TryAddWithoutValidation(ApiKeyHeaderName, vendorToken);

            var path = request.PathTemplate.Replace("{vendorId}", Uri.EscapeDataString(vendorId), StringComparison.Ordinal);
            var url = request.Query is { Count: > 0 } ? $"{baseUrl}/{path}?{BuildQueryString(request.Query)}" : $"{baseUrl}/{path}";

            using var httpRequest = new HttpRequestMessage(request.Method, url);
            if (request.Body is not null)
                httpRequest.Content = new StringContent(JsonSerializer.Serialize(request.Body), Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(httpRequest, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"İdefix API hata: {(int)response.StatusCode} - {content}");

            var data = string.IsNullOrWhiteSpace(content) ? EmptySuccessJson : content;
            return MarketplaceToolResult.Ok(ProviderCode, toolName, data, countResolver(data));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "İdefix isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    private static Task<MarketplaceToolResult> FailAsync(string toolName, string errorMessage)
        => Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, toolName, errorMessage));

    private static string ResolveBaseUrl(string? configuredBaseUrl, string defaultBaseUrl)
        => (string.IsNullOrWhiteSpace(configuredBaseUrl) ? defaultBaseUrl : configuredBaseUrl.Trim()).TrimEnd('/');

    private static string BuildQueryString(Dictionary<string, object> parameters)
        => string.Join("&", parameters.Select(p => $"{p.Key}={Uri.EscapeDataString(FormatQueryValue(p.Value))}"));

    private static string FormatQueryValue(object value) => value switch
    {
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    // ══════════════════════════════════════════════════════════════
    // Doğrulama
    // ══════════════════════════════════════════════════════════════

    private static string? ValidatePaging(int page, int limit, int? maxLimit)
    {
        if (page < 1)
            return "page 1 veya daha büyük olmalıdır.";

        if (limit < 1)
            return "limit 1 veya daha büyük olmalıdır.";

        return limit > maxLimit ? $"limit en fazla {maxLimit} olabilir." : null;
    }

    private static string? ValidateDateRange(DateTime? startDate, DateTime? endDate)
        => startDate.HasValue && endDate.HasValue && startDate > endDate
            ? "startDate, endDate değerinden büyük olamaz."
            : null;

    private static string? ValidateInventoryItems(List<IdefixInventoryItem> items)
    {
        if (items.Count == 0)
            return "items en az bir kalem içermelidir.";

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (string.IsNullOrWhiteSpace(item.Barcode))
                return $"items[{index}].barcode zorunludur.";

            if (item.Price is null && item.ComparePrice is null && item.InventoryQuantity is null
                && item.MaximumPurchasableQuantity is null && item.DeliveryDuration is null
                && item.DeliveryType is null && item.IsZoneSale is null)
                return $"items[{index}] için güncellenecek en az bir alan (price, inventoryQuantity ...) gönderilmelidir.";

            if (item.Price is <= 0m)
                return $"items[{index}].price 0'dan büyük olmalıdır.";

            if (item.ComparePrice is < 0m)
                return $"items[{index}].comparePrice 0 veya daha büyük olmalıdır.";

            if (item.InventoryQuantity is < 0 || item.MaximumPurchasableQuantity is < 0 || item.DeliveryDuration is < 0)
                return $"items[{index}] içindeki adet ve süre alanları 0 veya daha büyük olmalıdır.";

            var deliveryTypeError = ValidateAllowed(item.DeliveryType, $"items[{index}].deliveryType", DeliveryTypes);
            if (deliveryTypeError is not null)
                return deliveryTypeError;
        }

        return null;
    }

    private static string? ValidateInvoiceLink(string? invoiceLink)
    {
        if (string.IsNullOrWhiteSpace(invoiceLink))
            return "invoiceLink zorunludur.";

        return Uri.TryCreate(invoiceLink.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? null
            : "invoiceLink geçerli bir http/https adresi olmalıdır.";
    }

    private static string? ValidatePositiveId(long? id, string fieldName)
        => id is null or <= 0 ? $"{fieldName} zorunludur ve 0'dan büyük olmalıdır." : null;

    private static string? ValidateRequiredText(string? value, string fieldName)
        => string.IsNullOrWhiteSpace(value) ? $"{fieldName} zorunludur." : null;

    private static string? ValidateAllowed(string? value, string fieldName, string[] allowedValues)
    {
        if (string.IsNullOrWhiteSpace(value) || MatchAllowed(value, allowedValues) is not null)
            return null;

        return $"{fieldName} geçersiz. Geçerli değerler: {string.Join(", ", allowedValues)}.";
    }

    // İdefix değerleri büyük/küçük harfe duyarlı olabildiğinden (createAt) kullanıcı girdisi dokümandaki yazıma çevrilir.
    private static string? MatchAllowed(string? value, string[] allowedValues)
        => string.IsNullOrWhiteSpace(value)
            ? null
            : allowedValues.FirstOrDefault(allowed => allowed.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    // ══════════════════════════════════════════════════════════════
    // Ortak yardımcılar
    // ══════════════════════════════════════════════════════════════

    private static Dictionary<string, object> CreatePagingParameters(int page, int limit)
        => new()
        {
            ["page"] = page,
            ["limit"] = limit
        };

    // İdefix fiyat gönderilip tavsiye fiyatı istenmiyorsa comparePrice'ın 0 gönderilmesini ister.
    private static Dictionary<string, object> ToInventoryPayload(IdefixInventoryItem item)
    {
        var payload = new Dictionary<string, object> { ["barcode"] = item.Barcode!.Trim() };
        AddIfPresent(payload, "price", item.Price);
        AddIfPresent(payload, "comparePrice", item.ComparePrice ?? (item.Price.HasValue ? 0m : null));
        AddIfPresent(payload, "inventoryQuantity", item.InventoryQuantity);
        AddIfPresent(payload, "maximumPurchasableQuantity", item.MaximumPurchasableQuantity);
        AddIfPresent(payload, "deliveryDuration", item.DeliveryDuration);
        AddIfPresent(payload, "deliveryType", MatchAllowed(item.DeliveryType, DeliveryTypes));
        AddIfPresent(payload, "isZoneSale", item.IsZoneSale);
        return payload;
    }

    private static void AddIfPresent(Dictionary<string, object> parameters, string key, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text))
            return;

        parameters[key] = value;
    }

    private static string? NormalizeIdList(string? ids)
    {
        if (string.IsNullOrWhiteSpace(ids))
            return null;

        var parts = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length == 0 ? null : string.Join(",", parts);
    }

    // OMS tarihleri Türkiye saatiyle "yyyy/MM/dd HH:mm:ss" metni bekler; UTC gelen tarih yerel saate çevrilir.
    private static string? FormatOmsDate(DateTime? value)
        => value.HasValue ? ToTurkeyTime(value.Value).ToString(OmsDateFormat, CultureInfo.InvariantCulture) : null;

    // Soru uçları milisaniye cinsinden unix zaman damgası bekler; saat dilimi belirtilmemiş tarih Türkiye saati kabul edilir.
    private static long? ToUnixMilliseconds(DateTime? value)
    {
        if (!value.HasValue)
            return null;

        var utc = value.Value.Kind == DateTimeKind.Utc
            ? value.Value
            : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified), TurkeyTimeZone());

        return new DateTimeOffset(utc).ToUnixTimeMilliseconds();
    }

    private static DateTime ToTurkeyTime(DateTime value)
        => value.Kind == DateTimeKind.Utc ? TimeZoneInfo.ConvertTimeFromUtc(value, TurkeyTimeZone()) : value;

    private static TimeZoneInfo TurkeyTimeZone() => TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId);

    // Liste uçları ve tekil soru uçları aynı sayfalı zarfı ("items") döner.
    private static int? TryResolveItemCount(string json) => TryResolveArrayLength(json, "items");

    private static int? TryResolveArrayLength(string json, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
                return root.GetArrayLength();

            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty(propertyName, out var element)
                && element.ValueKind == JsonValueKind.Array
                    ? element.GetArrayLength()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
