using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// n11 entegrasyonu. Sipariş, ürün, fiyat/stok ve kategori REST (appKey/appSecret header'ı);
/// müşteri soruları, iadeler ve fatura linki SOAP (auth gövdede) servislerindedir.
/// </summary>
public class N11Service : IN11Service
{
    private const string ProviderCode = N11ToolNames.ProviderCode;
    private const string DefaultBaseUrl = "https://api.n11.com/";
    private const string DefaultIntegrator = "AIMessage";
    private const string N11FaturamViewUrl = "https://ebelge.n11faturam.com/ViewDocument.aspx";
    private const string SoapDateFormat = "dd/MM/yyyy";
    private const string SoapSuccessStatus = "success";
    private const string CategoryCacheKey = "n11:categories";

    private const int MaxOrderPageSize = 100;
    private const int MaxProductPageSize = 250;
    private const int MaxPriceStockItems = 1000;
    private const int MaxTaskDetailPageSize = 1000;
    private const int MaxQuestionPageSize = 100;
    private const int MaxAnswerLength = 2048;
    private const int MaxInvoiceUrlLength = 2048;
    private const int MaxCategorySearchResults = 200;
    private const int DefaultQuestionLookbackDays = 7;

    // n11 tarih filtrelerini Türkiye saatine (GMT+3) göre yorumlar.
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);
    private static readonly TimeSpan CategoryCacheDuration = TimeSpan.FromHours(6);
    private static readonly CompareInfo TurkishCompare = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
    private static readonly Regex InvoiceNumberPattern = new("^[A-Za-z0-9]{3}[0-9]{13}$", RegexOptions.Compiled);

    private static readonly string[] OrderStatuses = ["Created", "Picking", "Shipped", "Cancelled", "Delivered", "Unpacked", "UnSupplied"];
    private static readonly string[] Senders = ["SELLER", "N11", "ALL"];
    private static readonly string[] SortDirections = ["ASC", "DESC"];
    private static readonly string[] SaleStatuses = ["On_Sale", "Out_Of_Stock"];
    private static readonly string[] ProductStatuses = ["Active", "InCatalogApproval", "Suspended", "CatalogRejected", "Prohibited", "Unlisted", "InApproval"];
    private static readonly string[] CurrencyTypes = ["TL", "USD", "EUR"];
    private static readonly string[] QuestionStatuses = ["OPEN", "CLOSED"];
    private static readonly string[] ClaimStatuses = ["REQUESTED", "CANCELLED", "DENIED", "PENDING", "PENDED", "APPROVED", "MANUAL_REFUND", "ALL"];
    private static readonly string[] ClaimExecuters = ["BUYER", "SELLER", "OPERATOR", "SYSTEM", "SHIPMENT"];
    private static readonly string[] ClaimSearchInfoTypes = ["BUYEREMAIL", "RECIPIENTS", "BUYERNAME", "ORDERID", "PRODUCTID"];
    private static readonly string[] ReturnShipmentTypes = ["CUSTOM", "CAMPAIGN"];

    private static readonly XNamespace SoapEnvelopeNs = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace N11SchemaNs = "http://www.n11.com/ws/schemas";

    private static readonly JsonSerializerOptions JsonReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<N11Service> _logger;

    public N11Service(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogContextAccessor contextAccessor,
        IMemoryCache memoryCache,
        ILogger<N11Service> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _contextAccessor = contextAccessor;
        _memoryCache = memoryCache;
        _logger = logger;
    }

    /// <summary>
    /// Şirketin n11 bağlantı bilgileri.
    /// </summary>
    private sealed record N11Connection(string AppKey, string AppSecret, string BaseUrl, string Integrator);

    /// <summary>
    /// n11 SOAP servisleri; değer WSDL'deki soap:address yoludur.
    /// </summary>
    private static class SoapService
    {
        public const string Product = "ws/productService/";
        public const string Return = "ws/returnService/";
        public const string SellerInvoice = "ws/sellerInvoiceService/";
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// GET /rest/delivery/v1/shipmentPackages ile sipariş paketlerini listeler.
    /// </summary>
    public Task<N11OrderPage> GetOrdersAsync(Guid companyId, N11OrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        ValidatePaging(query.Page, query.Size, MaxOrderPageSize);
        ValidateDateRange(query.StartDate, query.EndDate);

        var parameters = new List<string> { $"page={query.Page}", $"size={query.Size}" };
        AddDateIfPresent(parameters, "startDate", query.StartDate);
        AddDateIfPresent(parameters, "endDate", query.EndDate);
        AddIfNotEmpty(parameters, "orderNumber", query.OrderNumber);
        AddIfNotEmpty(parameters, "packageIds", query.PackageId);
        AddIfNotEmpty(parameters, "status", ResolveAllowedValue(query.Status, OrderStatuses, "status"));
        AddIfNotEmpty(parameters, "orderByDirection", ResolveAllowedValue(query.OrderByDirection, SortDirections, "orderByDirection"));
        AddIfNotEmpty(parameters, "sender", ResolveAllowedValue(query.Sender, Senders, "sender"));
        if (query.IsSortByLastModifiedDate.HasValue)
            parameters.Add($"orderByField={(query.IsSortByLastModifiedDate.Value ? "true" : "false")}");

        return RunWithLogContextAsync(companyId, N11ToolNames.GetOrders, () =>
            SendRestAsync<N11OrderPage>(companyId, HttpMethod.Get, $"rest/delivery/v1/shipmentPackages?{string.Join("&", parameters)}", null, cancellationToken));
    }

    /// <summary>
    /// SellerInvoiceService.SaveLinkSellerInvoice ile siparişe fatura linki kaydeder.
    /// </summary>
    public Task<N11InvoiceLinkResponse> SaveInvoiceLinkAsync(Guid companyId, N11InvoiceLinkRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RunWithLogContextAsync(companyId, N11ToolNames.SaveInvoiceLink, () =>
            SaveInvoiceLinkCoreAsync(companyId, request, cancellationToken));
    }

    /// <summary>
    /// n11faturam görüntüleme linkini üretir (e-arşiv: arcinv, e-fatura: outinvoice) ve siparişe kaydeder.
    /// </summary>
    public Task<N11InvoiceLinkResponse> SaveN11FaturamInvoiceLinkAsync(Guid companyId, N11FaturamInvoiceLinkRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var taxNumber = RequireText(request.TaxNumber, "taxNumber");
        if (taxNumber.Length is not (10 or 11) || !taxNumber.All(char.IsAsciiDigit))
            throw AppErrors.N11InvalidRequest("taxNumber 10 haneli VKN veya 11 haneli TCKN olmalıdır.");

        if (!Guid.TryParse(RequireText(request.InvoiceUuid, "invoiceUuid"), out var invoiceUuid))
            throw AppErrors.N11InvalidRequest("invoiceUuid geçerli bir UUID olmalıdır.");

        var documentType = request.IsEInvoice ? "outinvoice" : "arcinv";
        var url = $"{N11FaturamViewUrl}?ID={taxNumber}&UUID={invoiceUuid.ToString().ToUpperInvariant()}&doctype={documentType}";
        var linkRequest = new N11InvoiceLinkRequest(request.OrderNumber, url, request.InvoiceNumber, request.InvoiceDate);

        return RunWithLogContextAsync(companyId, N11ToolNames.SaveN11FaturamInvoiceLink, () =>
            SaveInvoiceLinkCoreAsync(companyId, linkRequest, cancellationToken));
    }

    private async Task<N11InvoiceLinkResponse> SaveInvoiceLinkCoreAsync(Guid companyId, N11InvoiceLinkRequest request, CancellationToken cancellationToken)
    {
        var orderNumber = RequireText(request.OrderNumber, "orderNumber");
        var url = RequireText(request.Url, "url");

        if (url.Length > MaxInvoiceUrlLength
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps)
            throw AppErrors.N11InvalidRequest($"url https ile başlayan geçerli bir adres olmalı ve en fazla {MaxInvoiceUrlLength} karakter olmalıdır.");

        var invoiceNumber = request.InvoiceNumber?.Trim();
        if (!string.IsNullOrEmpty(invoiceNumber) && !InvoiceNumberPattern.IsMatch(invoiceNumber))
            throw AppErrors.N11InvalidRequest("invoiceNumber 3 alfanümerik karakter + 13 rakam olmalıdır (ör. N112026000000001).");

        var content = new List<object>
        {
            new XElement("url", url),
            new XElement("orderNumber", orderNumber)
        };
        if (!string.IsNullOrEmpty(invoiceNumber))
            content.Add(new XElement("invoiceNumber", invoiceNumber));
        if (request.InvoiceDate.HasValue)
            content.Add(new XElement("invoiceDateTime", ToTurkeyUnixMilliseconds(request.InvoiceDate.Value)));

        var response = await SendSoapAsync(companyId, SoapService.SellerInvoice, "SaveLinkSellerInvoiceRequest", content, cancellationToken);

        return new N11InvoiceLinkResponse(
            Text(response, "orderNumber") ?? orderNumber,
            Text(response, "url") ?? url,
            Text(response, "invoiceNumber") ?? invoiceNumber,
            Long(response, "invoiceDateTime"));
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// GET /ms/product-query ile satıcı ürünlerini listeler.
    /// </summary>
    public Task<N11ProductPage> GetProductsAsync(Guid companyId, N11ProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        ValidatePaging(query.Page, query.Size, MaxProductPageSize);

        var parameters = new List<string> { $"page={query.Page}", $"size={query.Size}" };
        if (query.Id.HasValue)
            parameters.Add($"id={query.Id.Value}");
        AddIfNotEmpty(parameters, "productMainId", query.ProductMainId);
        AddIfNotEmpty(parameters, "stockCode", query.StockCode);
        AddIfNotEmpty(parameters, "saleStatus", ResolveAllowedValue(query.SaleStatus, SaleStatuses, "saleStatus"));
        AddIfNotEmpty(parameters, "productStatus", ResolveAllowedValue(query.ProductStatus, ProductStatuses, "productStatus"));
        AddIfNotEmpty(parameters, "brandName", query.BrandName);
        if (query.CategoryIds is { Count: > 0 })
            parameters.Add($"categoryIds={string.Join(",", query.CategoryIds)}");
        AddIfNotEmpty(parameters, "sender", ResolveAllowedValue(query.Sender, Senders, "sender"));

        return RunWithLogContextAsync(companyId, N11ToolNames.GetProducts, () =>
            SendRestAsync<N11ProductPage>(companyId, HttpMethod.Get, $"ms/product-query?{string.Join("&", parameters)}", null, cancellationToken));
    }

    /// <summary>
    /// POST /ms/product/tasks/price-stock-update ile fiyat/stok günceller; dönen task id ile sonuç sorgulanır.
    /// </summary>
    public Task<N11ProductTaskResponse> UpdatePriceAndStockAsync(Guid companyId, N11PriceStockUpdateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        if (items.Count == 0 || items.Count > MaxPriceStockItems)
            throw AppErrors.N11InvalidRequest($"items 1 ile {MaxPriceStockItems} arasında kalem içermelidir.");

        var skus = items.Select(ToPriceStockSku).ToList();

        return RunWithLogContextAsync(companyId, N11ToolNames.UpdatePriceAndStock, async () =>
        {
            var connection = await GetConnectionAsync(companyId, cancellationToken);
            var body = new { payload = new { integrator = connection.Integrator, skus } };
            return await SendRestAsync<N11ProductTaskResponse>(companyId, HttpMethod.Post, "ms/product/tasks/price-stock-update", body, cancellationToken, connection);
        });
    }

    /// <summary>
    /// POST /ms/product/task-details/page-query ile task'ın SKU bazlı sonucunu getirir.
    /// </summary>
    public Task<N11TaskDetailResponse> GetTaskDetailAsync(Guid companyId, N11TaskDetailQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.TaskId is null or <= 0)
            throw AppErrors.N11InvalidRequest("taskId zorunludur.");

        ValidatePaging(query.Page, query.Size, MaxTaskDetailPageSize);

        var body = new { taskId = query.TaskId.Value, pageable = new { page = query.Page, size = query.Size } };

        return RunWithLogContextAsync(companyId, N11ToolNames.GetTaskDetail, () =>
            SendRestAsync<N11TaskDetailResponse>(companyId, HttpMethod.Post, "ms/product/task-details/page-query", body, cancellationToken));
    }

    // ══════════════════════════════════════════════════════════════
    // Kategori
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// GET /cdn/categories ile tüm kategori ağacını getirir. Ağaç tüm satıcılarda aynı olduğundan
    /// şirketten bağımsız önbelleklenir.
    /// </summary>
    public async Task<N11CategoryTree> GetCategoriesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        if (_memoryCache.TryGetValue(CategoryCacheKey, out N11CategoryTree? cached) && cached is not null)
            return cached;

        var tree = await RunWithLogContextAsync(companyId, N11ToolNames.GetCategories, () =>
            SendRestAsync<N11CategoryTree>(companyId, HttpMethod.Get, "cdn/categories", null, cancellationToken));

        _memoryCache.Set(CategoryCacheKey, tree, CategoryCacheDuration);
        return tree;
    }

    /// <summary>
    /// Kategori ağacında ada göre arar.
    /// </summary>
    public async Task<List<N11CategoryMatch>> SearchCategoriesAsync(Guid companyId, N11CategorySearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var term = RequireText(query.Name, "name");
        if (query.MaxResults is < 1 or > MaxCategorySearchResults)
            throw AppErrors.N11InvalidRequest($"maxResults 1 ile {MaxCategorySearchResults} arasında olmalıdır.");

        var tree = await GetCategoriesAsync(companyId, cancellationToken);
        var matches = new List<N11CategoryMatch>();
        CollectCategoryMatches(tree.Categories, null, term, query.IsLeafOnly, query.MaxResults, matches);
        return matches;
    }

    private static void CollectCategoryMatches(
        IEnumerable<N11Category>? categories,
        string? parentPath,
        string term,
        bool isLeafOnly,
        int maxResults,
        List<N11CategoryMatch> matches)
    {
        foreach (var category in categories ?? [])
        {
            if (matches.Count >= maxResults)
                return;

            var name = category.Name ?? string.Empty;
            var path = parentPath is null ? name : $"{parentPath} > {name}";
            var isLeaf = category.SubCategories is null or { Count: 0 };

            if ((!isLeafOnly || isLeaf) && TurkishCompare.IndexOf(name, term, CompareOptions.IgnoreCase) >= 0)
                matches.Add(new N11CategoryMatch(category.Id, category.ParentId, name, path, isLeaf));

            CollectCategoryMatches(category.SubCategories, path, term, isLeafOnly, maxResults, matches);
        }
    }

    // ══════════════════════════════════════════════════════════════
    // Müşteri soruları (ProductService)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// GetProductQuestionList ile soruları listeler. n11 tarih aralığını zorunlu tuttuğu için boş gelen uçlar
    /// son <see cref="DefaultQuestionLookbackDays"/> güne tamamlanır.
    /// </summary>
    public Task<N11QuestionListResponse> GetCustomerQuestionsAsync(Guid companyId, N11QuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        ValidatePaging(query.Page, query.Size, MaxQuestionPageSize);

        var endDate = query.EndDate ?? DateTime.UtcNow;
        var startDate = query.StartDate ?? endDate.AddDays(-DefaultQuestionLookbackDays);
        ValidateDateRange(startDate, endDate);

        var status = ResolveAllowedValue(query.Status, QuestionStatuses, "status") ?? "OPEN";
        var content = new object[]
        {
            new XElement("productQuestionSearch",
                new XElement("productId", query.ProductId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
                new XElement("buyerEmail", query.BuyerEmail?.Trim() ?? string.Empty),
                new XElement("subject", query.Subject?.Trim() ?? string.Empty),
                new XElement("status", status),
                new XElement("startDate", ToSoapDate(startDate)),
                new XElement("endDate", ToSoapDate(endDate))),
            new XElement("pagingData",
                new XElement("currentPage", query.Page),
                new XElement("pageSize", query.Size))
        };

        return RunWithLogContextAsync(companyId, N11ToolNames.GetCustomerQuestions, async () =>
        {
            var response = await SendSoapAsync(companyId, SoapService.Product, "GetProductQuestionListRequest", content, cancellationToken);
            var questions = Children(Child(response, "productQuestions"), "productQuestion")
                .Select(item => new N11Question(
                    Long(item, "id"),
                    Long(item, "productId"),
                    Text(item, "productTitle"),
                    Text(item, "questionSubject"),
                    Text(item, "question"),
                    Text(item, "answer")))
                .ToList();

            return new N11QuestionListResponse(questions, ReadPaging(response));
        });
    }

    /// <summary>
    /// GetProductQuestionDetail ile soru detayını getirir.
    /// </summary>
    public Task<N11QuestionDetail> GetCustomerQuestionDetailAsync(Guid companyId, N11QuestionDetailQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var questionId = RequirePositiveId(query.QuestionId, "questionId");

        return RunWithLogContextAsync(companyId, N11ToolNames.GetCustomerQuestionDetail, async () =>
        {
            var response = await SendSoapAsync(companyId, SoapService.Product, "GetProductQuestionDetailRequest",
                [new XElement("productQuestionId", questionId)], cancellationToken);
            var item = Child(response, "productQuestion")
                ?? throw AppErrors.N11ApiError($"n11 {questionId} numaralı soruyu döndürmedi.");

            return new N11QuestionDetail(
                questionId,
                Long(item, "productId"),
                Text(item, "productTitle"),
                Text(item, "productStatus"),
                Text(item, "questionSubject"),
                Text(item, "question"),
                Text(item, "answer"),
                Text(item, "fullName"),
                Text(item, "email"),
                Text(item, "status"),
                Text(item, "questionDate"),
                Text(item, "answeredDate"),
                Text(item, "sellerExpose"),
                Text(item, "buyerExpose"));
        });
    }

    /// <summary>
    /// SaveProductAnswer ile soruyu yanıtlar.
    /// </summary>
    public Task<N11OperationResponse> AnswerCustomerQuestionAsync(Guid companyId, N11AnswerQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var questionId = RequirePositiveId(request.QuestionId, "questionId");
        var answer = RequireText(request.Answer, "answer");
        if (answer.Length > MaxAnswerLength)
            throw AppErrors.N11InvalidRequest($"answer en fazla {MaxAnswerLength} karakter olabilir.");

        return RunWithLogContextAsync(companyId, N11ToolNames.AnswerCustomerQuestion, () =>
            SendSoapOperationAsync(companyId, SoapService.Product, "SaveProductAnswerRequest",
                [new XElement("productQuestionId", questionId), new XElement("answer", answer)], cancellationToken));
    }

    // ══════════════════════════════════════════════════════════════
    // İade (ReturnService)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// ClaimReturnList ile iade taleplerini listeler.
    /// </summary>
    public Task<N11ClaimListResponse> GetClaimsAsync(Guid companyId, N11ClaimQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 0)
            throw AppErrors.N11InvalidRequest("page 0 veya daha büyük olmalıdır.");

        ValidateDateRange(query.StartDate, query.EndDate);

        var searchInfoType = ResolveAllowedValue(query.SearchInfoType, ClaimSearchInfoTypes, "searchInfoType");
        if (searchInfoType is not null && string.IsNullOrWhiteSpace(query.SearchQuery))
            throw AppErrors.N11InvalidRequest("searchInfoType verildiğinde searchQuery zorunludur.");

        var content = new object[]
        {
            new XElement("searchData",
                new XElement("status", ResolveAllowedValue(query.Status, ClaimStatuses, "status") ?? "REQUESTED"),
                new XElement("executer", ResolveAllowedValue(query.Executer, ClaimExecuters, "executer") ?? string.Empty),
                new XElement("searchInfoType", searchInfoType ?? string.Empty),
                new XElement("searchQuery", query.SearchQuery?.Trim() ?? string.Empty),
                new XElement("sender", ResolveAllowedValue(query.Sender, Senders, "sender") ?? string.Empty),
                new XElement("period",
                    new XElement("startDate", query.StartDate.HasValue ? ToSoapDate(query.StartDate.Value) : string.Empty),
                    new XElement("endDate", query.EndDate.HasValue ? ToSoapDate(query.EndDate.Value) : string.Empty))),
            new XElement("pagingData", new XElement("currentPage", query.Page))
        };

        return RunWithLogContextAsync(companyId, N11ToolNames.GetClaims, async () =>
        {
            var response = await SendSoapAsync(companyId, SoapService.Return, "ClaimReturnListRequest", content, cancellationToken);
            var claims = Children(Child(response, "claimReturnList"), "claimReturn").Select(ToClaim).ToList();
            return new N11ClaimListResponse(claims, ReadPaging(response));
        });
    }

    /// <summary>
    /// ClaimReturnDenyReasonTypes ile ret nedenlerini getirir.
    /// </summary>
    public Task<List<N11ReasonType>> GetClaimDenyReasonsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => RunWithLogContextAsync(companyId, N11ToolNames.GetClaimDenyReasons, () =>
            GetReasonTypesAsync(companyId, "ClaimReturnDenyReasonTypesRequest", cancellationToken));

    /// <summary>
    /// ClaimReturnPendingReasonTypes ile erteleme nedenlerini getirir.
    /// </summary>
    public Task<List<N11ReasonType>> GetClaimPendingReasonsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => RunWithLogContextAsync(companyId, N11ToolNames.GetClaimPendingReasons, () =>
            GetReasonTypesAsync(companyId, "ClaimReturnPendingReasonTypesRequest", cancellationToken));

    /// <summary>
    /// ClaimReturnApprove ile iade talebini onaylar.
    /// </summary>
    public Task<N11OperationResponse> ApproveClaimAsync(Guid companyId, N11ApproveClaimRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var content = new List<object> { new XElement("claimReturnId", RequirePositiveId(request.ClaimReturnId, "claimReturnId")) };
        if (!string.IsNullOrWhiteSpace(request.SplitQuantity))
            content.Add(new XElement("splitQuantity", request.SplitQuantity.Trim()));

        return RunWithLogContextAsync(companyId, N11ToolNames.ApproveClaim, () =>
            SendSoapOperationAsync(companyId, SoapService.Return, "ClaimReturnApproveRequest", content, cancellationToken));
    }

    /// <summary>
    /// ClaimReturnDeny ile iade talebini reddeder.
    /// </summary>
    public Task<N11OperationResponse> DenyClaimAsync(Guid companyId, N11DenyClaimRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var content = new List<object>
        {
            new XElement("claimReturnId", RequirePositiveId(request.ClaimReturnId, "claimReturnId")),
            new XElement("denyReasonId", RequirePositiveId(request.DenyReasonId, "denyReasonId")),
            new XElement("denyReasonNote", RequireText(request.DenyReasonNote, "denyReasonNote")),
            new XElement("returnShipmentType", ResolveAllowedValue(request.ReturnShipmentType, ReturnShipmentTypes, "returnShipmentType") ?? string.Empty),
            new XElement("shipmentCompanyId", request.ShipmentCompanyId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
            new XElement("trackingNumber", request.TrackingNumber?.Trim() ?? string.Empty),
            new XElement("deliveryReceiptNumber", request.DeliveryReceiptNumber?.Trim() ?? string.Empty),
            new XElement("imageFirstUrl", request.ImageFirstUrl?.Trim() ?? string.Empty),
            new XElement("imageSecondUrl", request.ImageSecondUrl?.Trim() ?? string.Empty),
            new XElement("imageThirdUrl", request.ImageThirdUrl?.Trim() ?? string.Empty),
            new XElement("videoUrl", request.VideoUrl?.Trim() ?? string.Empty)
        };
        if (!string.IsNullOrWhiteSpace(request.SplitQuantity))
            content.Add(new XElement("splitQuantity", request.SplitQuantity.Trim()));

        return RunWithLogContextAsync(companyId, N11ToolNames.DenyClaim, () =>
            SendSoapOperationAsync(companyId, SoapService.Return, "ClaimReturnDenyRequest", content, cancellationToken));
    }

    /// <summary>
    /// ClaimReturnPending ile iade talebini erteler.
    /// </summary>
    public Task<N11OperationResponse> PendClaimAsync(Guid companyId, N11PendClaimRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.PendingDayCount is null or <= 0)
            throw AppErrors.N11InvalidRequest("pendingDayCount 0'dan büyük olmalıdır.");

        var content = new object[]
        {
            new XElement("claimReturnId", RequirePositiveId(request.ClaimReturnId, "claimReturnId")),
            new XElement("pendingReasonId", RequirePositiveId(request.PendingReasonId, "pendingReasonId")),
            new XElement("pendingDayCount", request.PendingDayCount.Value),
            new XElement("pendingReasonNote", RequireText(request.PendingReasonNote, "pendingReasonNote"))
        };

        return RunWithLogContextAsync(companyId, N11ToolNames.PendClaim, () =>
            SendSoapOperationAsync(companyId, SoapService.Return, "ClaimReturnPendingRequest", content, cancellationToken));
    }

    private async Task<List<N11ReasonType>> GetReasonTypesAsync(Guid companyId, string requestName, CancellationToken cancellationToken)
    {
        var response = await SendSoapAsync(companyId, SoapService.Return, requestName, [], cancellationToken);

        // Nedenler yanıt altında tekrarlanan id/value çiftleridir; sarmalayıcı adı servise göre değiştiği için yapıdan okunur.
        return response.Descendants()
            .Where(element => Child(element, "id") is not null && Child(element, "value") is not null)
            .Select(element => new N11ReasonType(Long(element, "id"), Text(element, "value")))
            .ToList();
    }

    private static N11Claim ToClaim(XElement item) => new(
        Long(item, "claimReturnId"),
        Text(item, "status"),
        Text(item, "executer"),
        Text(item, "returnReasonType"),
        Text(item, "returnReasonDescription"),
        Text(item, "orderNumber"),
        Text(item, "shipmentMethod"),
        Text(item, "bundleName"),
        Text(item, "sellerCampaignNumber"),
        Text(item, "requestDate"),
        Text(item, "pendingRequestDate"),
        Text(item, "pendedDate"),
        Text(item, "cancelledDate"),
        Text(item, "deniedDate"),
        Text(item, "approvedDate"),
        Text(item, "sellerShipmentCompany"),
        Text(item, "sellerTrackingNumber"),
        Text(item, "productId"),
        Text(item, "productName"),
        Text(item, "attributesNames"),
        Text(item, "quantity"),
        Decimal(item, "unitPrice"),
        Decimal(item, "finalPrice"),
        Text(item, "shipmentCompany"),
        Text(item, "trackingNumber"),
        Text(item, "deliveryFeeType"),
        Text(item, "campaignNumber"),
        Text(item, "buyerPhone"),
        Text(item, "buyerEmail"),
        Text(item, "buyerName"),
        Text(item, "paymentDate"),
        Long(item, "skuId"),
        Text(item, "approvalRemainingTime"),
        Text(item, "sender"));

    // ══════════════════════════════════════════════════════════════
    // HTTP çalıştırma
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Router dışından (ör. controller) gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// Router zaten bağlam açtıysa onunkini korur.
    /// </summary>
    private async Task<T> RunWithLogContextAsync<T>(Guid companyId, string toolName, Func<Task<T>> action)
    {
        var isLocalContext = _contextAccessor.Current == null;
        if (isLocalContext)
            _contextAccessor.Set(companyId, ProviderCode, toolName);

        try
        {
            return await action();
        }
        finally
        {
            if (isLocalContext)
                _contextAccessor.Clear();
        }
    }

    private async Task<N11Connection> GetConnectionAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var baseUrl = credentials.Get("base_url")?.Trim() ?? DefaultBaseUrl;

        return new N11Connection(
            credentials.Require("api_key"),
            credentials.Require("api_secret"),
            baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/",
            credentials.Get("integrator")?.Trim() ?? DefaultIntegrator);
    }

    /// <summary>
    /// REST isteği: kimlik appKey/appSecret header'ında gider, yanıt JSON olarak <typeparamref name="T"/>'ye çözülür.
    /// </summary>
    private async Task<T> SendRestAsync<T>(
        Guid companyId,
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken,
        N11Connection? connection = null) where T : new()
    {
        connection ??= await GetConnectionAsync(companyId, cancellationToken);

        using var client = _httpClientFactory.CreateClient("extension-http-logger");
        using var request = new HttpRequestMessage(method, connection.BaseUrl + path);
        request.Headers.Add("appKey", connection.AppKey);
        request.Headers.Add("appSecret", connection.AppSecret);
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body, JsonWriteOptions), Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("n11 REST isteği başarısız. CompanyId={CompanyId}, Path={Path}, Status={Status}", companyId, path, (int)response.StatusCode);
            throw AppErrors.N11ApiError($"n11 API hata: {(int)response.StatusCode} - {content}");
        }

        if (string.IsNullOrWhiteSpace(content))
            return new T();

        try
        {
            return JsonSerializer.Deserialize<T>(content, JsonReadOptions) ?? new T();
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "n11 yanıtı çözülemedi. CompanyId={CompanyId}, Path={Path}", companyId, path);
            throw AppErrors.N11ApiError($"n11 yanıtı beklenen biçimde değil: {ex.Message}");
        }
    }

    /// <summary>
    /// Yalnızca sonuç durumu dönen SOAP yazma işlemleri.
    /// </summary>
    private async Task<N11OperationResponse> SendSoapOperationAsync(
        Guid companyId,
        string servicePath,
        string requestName,
        IEnumerable<object> content,
        CancellationToken cancellationToken)
    {
        await SendSoapAsync(companyId, servicePath, requestName, content, cancellationToken);
        return new N11OperationResponse(true, requestName[..^"Request".Length]);
    }

    /// <summary>
    /// SOAP isteği: zarfı auth ile kurar, yanıt gövdesindeki XxxResponse elemanını döner.
    /// SOAP Fault veya <c>result.status != success</c> durumunda n11'in hata mesajıyla <see cref="AppErrors.N11ApiError"/> fırlatır.
    /// </summary>
    private async Task<XElement> SendSoapAsync(
        Guid companyId,
        string servicePath,
        string requestName,
        IEnumerable<object> content,
        CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(companyId, cancellationToken);

        var envelope = new XDocument(
            new XElement(SoapEnvelopeNs + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soapenv", SoapEnvelopeNs),
                new XAttribute(XNamespace.Xmlns + "sch", N11SchemaNs),
                new XElement(SoapEnvelopeNs + "Header"),
                new XElement(SoapEnvelopeNs + "Body",
                    new XElement(N11SchemaNs + requestName,
                        new XElement("auth",
                            new XElement("appKey", connection.AppKey),
                            new XElement("appSecret", connection.AppSecret)),
                        content))));

        using var client = _httpClientFactory.CreateClient("extension-http-logger");
        using var request = new HttpRequestMessage(HttpMethod.Post, connection.BaseUrl + servicePath)
        {
            Content = new StringContent(envelope.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "text/xml")
        };
        request.Headers.Add("SOAPAction", "\"\"");

        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        XDocument document;
        try
        {
            document = XDocument.Parse(body);
        }
        catch (XmlException)
        {
            _logger.LogWarning("n11 SOAP yanıtı XML değil. CompanyId={CompanyId}, Operation={Operation}, Status={Status}", companyId, requestName, (int)response.StatusCode);
            throw AppErrors.N11ApiError($"n11 SOAP hata: {(int)response.StatusCode} - {body}");
        }

        var soapBody = document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Body")
            ?? throw AppErrors.N11ApiError("n11 SOAP yanıtında Body bulunamadı.");

        var fault = Child(soapBody, "Fault");
        if (fault is not null)
            throw AppErrors.N11ApiError($"n11 SOAP hata: {Text(fault, "faultstring") ?? fault.Value}");

        var responseElement = soapBody.Elements().FirstOrDefault()
            ?? throw AppErrors.N11ApiError("n11 SOAP yanıtı boş.");

        var result = Child(responseElement, "result");
        var status = Text(result, "status");
        if (!string.Equals(status, SoapSuccessStatus, StringComparison.OrdinalIgnoreCase))
        {
            var errorCode = Text(result, "errorCode");
            var errorMessage = Text(result, "errorMessage") ?? "n11 işlemi başarısız döndü.";
            throw AppErrors.N11ApiError(errorCode is null ? errorMessage : $"{errorCode}: {errorMessage}");
        }

        return responseElement;
    }

    // ══════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════

    private static object ToPriceStockSku(N11PriceStockItem item)
    {
        var stockCode = RequireText(item.StockCode, "stockCode");

        if (item.ListPrice.HasValue != item.SalePrice.HasValue)
            throw AppErrors.N11InvalidRequest($"{stockCode}: fiyat güncellemesinde listPrice ve salePrice birlikte gönderilmelidir.");

        if (item.SalePrice is <= 0 || item.ListPrice is <= 0)
            throw AppErrors.N11InvalidRequest($"{stockCode}: fiyatlar 0'dan büyük olmalıdır.");

        if (item.SalePrice > item.ListPrice)
            throw AppErrors.N11InvalidRequest($"{stockCode}: salePrice, listPrice değerinden büyük olamaz.");

        if (item.Quantity is < 0)
            throw AppErrors.N11InvalidRequest($"{stockCode}: quantity negatif olamaz.");

        if (!item.ListPrice.HasValue && !item.Quantity.HasValue)
            throw AppErrors.N11InvalidRequest($"{stockCode}: fiyat veya stok alanlarından en az biri gönderilmelidir.");

        return new
        {
            stockCode,
            listPrice = ToTwoDecimals(item.ListPrice),
            salePrice = ToTwoDecimals(item.SalePrice),
            quantity = item.Quantity,
            currencyType = ResolveAllowedValue(item.CurrencyType, CurrencyTypes, "currencyType")
        };
    }

    // n11 fiyatları noktadan sonra tam iki haneyle ister; decimal ölçeği JSON'a aynen yazıldığı için 2'ye sabitlenir.
    private static decimal? ToTwoDecimals(decimal? value)
        => value.HasValue ? decimal.Round(value.Value, 2, MidpointRounding.AwayFromZero) + 0.00m : null;

    private static void ValidatePaging(int page, int size, int maxSize)
    {
        if (page < 0)
            throw AppErrors.N11InvalidRequest("page 0 veya daha büyük olmalıdır.");

        if (size < 1 || size > maxSize)
            throw AppErrors.N11InvalidRequest($"size 1 ile {maxSize} arasında olmalıdır.");
    }

    private static void ValidateDateRange(DateTime? startDate, DateTime? endDate)
    {
        if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            throw AppErrors.N11InvalidRequest("startDate, endDate değerinden büyük olamaz.");
    }

    /// <summary>
    /// Serbest metin değeri n11'in kabul ettiği yazıma çevirir (büyük/küçük harf duyarsız); boşsa null.
    /// </summary>
    private static string? ResolveAllowedValue(string? value, string[] allowedValues, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return allowedValues.FirstOrDefault(allowed => allowed.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw AppErrors.N11InvalidRequest($"{parameterName} geçersiz. Geçerli değerler: {string.Join(", ", allowedValues)}.");
    }

    private static string RequireText(string? value, string fieldName)
        => string.IsNullOrWhiteSpace(value) ? throw AppErrors.N11InvalidRequest($"{fieldName} zorunludur.") : value.Trim();

    private static long RequirePositiveId(long? value, string fieldName)
        => value is > 0 ? value.Value : throw AppErrors.N11InvalidRequest($"{fieldName} zorunludur ve 0'dan büyük olmalıdır.");

    private static void AddIfNotEmpty(List<string> parameters, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parameters.Add($"{key}={Uri.EscapeDataString(value.Trim())}");
    }

    private static void AddDateIfPresent(List<string> parameters, string key, DateTime? value)
    {
        if (value.HasValue)
            parameters.Add($"{key}={ToTurkeyUnixMilliseconds(value.Value)}");
    }

    /// <summary>
    /// Kind'ı belirtilmemiş tarih Türkiye saati kabul edilir; UTC/Local tarih olduğu an olarak çevrilir.
    /// </summary>
    private static long ToTurkeyUnixMilliseconds(DateTime value)
        => value.Kind == DateTimeKind.Unspecified
            ? new DateTimeOffset(value, TurkeyOffset).ToUnixTimeMilliseconds()
            : new DateTimeOffset(value).ToUnixTimeMilliseconds();

    private static string ToSoapDate(DateTime value)
    {
        var turkeyDate = value.Kind == DateTimeKind.Unspecified
            ? value
            : new DateTimeOffset(value).ToOffset(TurkeyOffset).DateTime;

        return turkeyDate.ToString(SoapDateFormat, CultureInfo.InvariantCulture);
    }

    private static N11PagingData? ReadPaging(XElement response)
    {
        var paging = Child(response, "pagingData");
        return paging is null
            ? null
            : new N11PagingData(Int(paging, "currentPage"), Int(paging, "pageSize"), Long(paging, "totalCount"), Int(paging, "pageCount"));
    }

    // SOAP yanıtındaki alt elemanlar namespace'siz gelir; önek farklarına takılmamak için yerel adla aranır.
    private static XElement? Child(XElement? parent, string localName)
        => parent?.Elements().FirstOrDefault(element => element.Name.LocalName == localName);

    private static IEnumerable<XElement> Children(XElement? parent, string localName)
        => parent?.Elements().Where(element => element.Name.LocalName == localName) ?? [];

    private static string? Text(XElement? parent, string localName)
    {
        var value = Child(parent, localName)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static long? Long(XElement? parent, string localName)
        => long.TryParse(Text(parent, localName), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static int? Int(XElement? parent, string localName)
        => int.TryParse(Text(parent, localName), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static decimal? Decimal(XElement? parent, string localName)
        => decimal.TryParse(Text(parent, localName), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
}
