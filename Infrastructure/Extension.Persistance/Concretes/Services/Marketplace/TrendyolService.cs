using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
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
/// Trendyol sipariş, ürün, müşteri sorusu ve iade operasyonları.
/// Okuma çağrılarının yanında soru cevaplama, iade onaylama ve stok/fiyat güncelleme gibi yazma çağrılarını da kapsar.
/// Yanıtlar Trendyol'un örnek servis cevaplarına göre modellenmiş tiplerle döner; doğrulama hatası InvalidOperationException fırlatır.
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
    private const string InventoryModule = "inventory";

    // Modülsüz uçlar (fatura linki): integration/sellers/{sellerId}/...
    private const string SellerRootModule = "";
    private const string ProductsInventoryToolName = "trendyol_get_products_inventory";
    private const string UpdatePriceAndInventoryToolName = "trendyol_update_price_and_inventory";
    private const string BatchRequestResultToolName = "trendyol_get_batch_request_result";
    private const string ProductBaseToolName = "trendyol_get_product_by_barcode";
    private const string ApprovedProductsToolName = "trendyol_get_products";
    private const string ApprovedProductsByCodeToolName = "trendyol_get_products_by_code";
    private const string ApprovedProductsByBarcodeToolName = "trendyol_get_products_by_barcode";
    private const string ApprovedProductsByDateToolName = "trendyol_get_products_by_date";
    private const string CustomerQuestionsToolName = "trendyol_get_customer_questions";
    private const string AnswerCustomerQuestionToolName = "trendyol_answer_customer_question";
    private const string ClaimsToolName = "trendyol_get_claims";
    private const string ApproveClaimItemsToolName = "trendyol_approve_claim_items";
    private const string SendInvoiceLinkToolName = "trendyol_send_invoice_link";
    private const string CustomersToolName = "trendyol_get_customers";
    private const string OrderSummaryToolName = "trendyol_get_order_summary";
    private const string OrdersByDateToolName = "trendyol_get_orders_by_date";
    private const string CancelledOrderStatus = "Cancelled";
    private const string InvalidOrderDateRangeMessage = "startDate, endDate değerinden büyük olamaz.";
    private const string StatusRequiredMessage = "dateType statusDate ise status zorunludur.";
    private const int MaxInventoryPageSize = 100;
    private const int MaxInventoryPagedResultWindow = 10_000;
    private const int MaxInventoryBarcodes = 50;
    private const int MaxPriceAndInventoryItems = 1000;
    private const int MaxStockQuantity = 20_000;

    // Trendyol sipariş listesinde startDate-endDate aralığı en fazla 2 hafta olabilir.
    private static readonly TimeSpan MaxOrderWindow = TimeSpan.FromDays(14);

    // Sipariş servisi en fazla bir ay geriye bakar.
    private static readonly TimeSpan MaxOrderLookback = TimeSpan.FromDays(30);
    private const int CustomerScanPageSize = 200;
    private const int MaxCustomerScanRequests = 40;
    private const int OrderSummaryPageSize = 200;
    private const int MaxOrderSummaryRequests = 75;

    // Pencerede bundan çok paket varsa pencere ikiye bölünür; derin sayfalara inilmez.
    private const int MaxOrderSummaryWindowPackages = 10_000;
    private static readonly TimeSpan MinOrderSummaryWindow = TimeSpan.FromHours(1);

    // Filtrenin saat dilimi belgelenmediğinden taranan aralık iki uçtan Türkiye saat farkı kadar geniş tutulur.
    private static readonly TimeSpan OrderSummaryScanMargin = TimeSpan.FromHours(3);
    private const int MaxQuestionPageSize = 50;
    private const int MaxQuestionDateRangeDays = 14;
    private const int MaxClaimPageSize = 50;
    private const int MinAnswerLength = 10;
    private const int MaxAnswerLength = 2000;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    // Stok/fiyat güncellemesinde yalnızca değişen alanlar gönderilir; verilmeyen alan null olarak yazılmaz.
    private static readonly JsonSerializerOptions WriteJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // Trendyol enum parametreleri büyük/küçük harfe duyarlıdır; gelen değer bu listelerdeki yazıma çevrilir.
    private static readonly string[] QuestionStatuses = ["WAITING_FOR_ANSWER", "ANSWERED", "REPORTED", "REJECTED", "UNANSWERED"];
    private static readonly string[] QuestionOrderByFields = ["CreatedDate", "LastModifiedDate"];
    private static readonly string[] SortDirections = ["ASC", "DESC"];
    private static readonly string[] ClaimItemStatuses = ["Created", "WaitingInAction", "Accepted", "Cancelled", "Rejected", "Unresolved", "InAnalysis", "WaitingFraudCheck"];
    private static readonly string[] ProductStatuses = ["archived", "blacklisted", "locked", "onSale", "notOnSale"];
    private static readonly string[] ProductDateQueryTypes = ["VARIANT_CREATED_DATE", "VARIANT_MODIFIED_DATE", "CONTENT_MODIFIED_DATE"];

    // ══════════════════════════════════════════════════════════════
    // Sipariş
    // ══════════════════════════════════════════════════════════════

    public Task<TrendyolOrderResponse?> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (toolName, path, validationError) = ResolveRequestParameters(query);
        ThrowIfInvalid(validationError);

        return ExecuteWithLogContextAsync<TrendyolOrderResponse>(companyId, toolName, ApiRequest.Get(OrderModule, path), cancellationToken);
    }

    public Task<TrendyolOrderResponse?> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(StartDate: startDate, EndDate: endDate, Page: page, Size: size, Status: status), cancellationToken);

    public Task<TrendyolOrderResponse> GetOrdersByOrderDateAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        ThrowIfInvalid(query.IsByStatusDate && string.IsNullOrWhiteSpace(query.Status) ? StatusRequiredMessage : null);

        var endDate = query.EndDate ?? DateTime.UtcNow;
        var statuses = ResolveScanStatuses(query.Status);

        // Duruma geçtiği ana göre listede paket artık başka durumda olabilir: bütün durumlar okunur, geçmişine bakılır.
        var scan = new TrendyolOrderScan(query.StartDate ?? endDate.AddDays(-1), endDate, query.Status,
            query.IsByStatusDate ? [.. statuses.OfType<string>()] : null);
        ThrowIfInvalid(scan.IsValidRange ? null : InvalidOrderDateRangeMessage);

        var page = Math.Max(0, query.Page);
        var size = Math.Max(1, query.Size);

        return RunWithLogContextAsync(companyId, OrdersByDateToolName, async () =>
        {
            var isComplete = await ScanOrderPackagesAsync(companyId, scan, query.IsByStatusDate ? [null] : statuses, cancellationToken);
            var packages = scan.Packages;

            return new TrendyolOrderResponse
            {
                Page = page,
                Size = size,
                TotalPages = (packages.Count + size - 1) / size,
                TotalElements = packages.Count,
                Content = packages.Skip(page * size).Take(size).ToList(),
                IsTruncated = !isComplete
            };
        });
    }

    public Task<TrendyolOrderSummary> GetOrderSummaryAsync(Guid companyId, TrendyolOrderSummaryQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate is null || query.EndDate is null)
            throw new InvalidOperationException("startDate ve endDate zorunludur.");

        var scan = new TrendyolOrderScan(query.StartDate.Value, query.EndDate.Value);
        ThrowIfInvalid(scan.IsValidRange ? null : InvalidOrderDateRangeMessage);

        return RunWithLogContextAsync(companyId, OrderSummaryToolName, async () =>
        {
            var isComplete = await ScanOrderPackagesAsync(companyId, scan, ResolveScanStatuses(null), cancellationToken);
            return TrendyolOrderSummaryBuilder.Build(scan, isTruncated: !isComplete);
        });
    }

    /// <summary>
    /// Taranacak durumlar; null bütün durumlardır. İptal istenince özetin iptal saydığı bütün durumlar okunur.
    /// </summary>
    private static IReadOnlyList<string?> ResolveScanStatuses(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return [null];

        var code = status.Trim();
        return code.Equals(CancelledOrderStatus, StringComparison.OrdinalIgnoreCase)
            ? [.. TrendyolOrderSummaryBuilder.CancelledStatuses]
            : [code];
    }

    /// <summary>
    /// Aralığın başından bugüne kadar hareket gören bütün paketleri okur: siparişin son hareketi sipariş tarihinden önce
    /// olamaz, aralıktaki siparişlerin hepsi bunların içindedir. İstek sınırına varılırsa false döner.
    /// </summary>
    private async Task<bool> ScanOrderPackagesAsync(Guid companyId, TrendyolOrderScan scan, IReadOnlyList<string?> statuses, CancellationToken cancellationToken)
    {
        var requestCount = 0;

        foreach (var status in statuses)
        {
            var windows = BuildOrderWindows(scan.StartDateUtc - OrderSummaryScanMargin, DateTime.UtcNow + OrderSummaryScanMargin);

            while (windows.TryPop(out var window))
            {
                for (var page = 0; ; page++)
                {
                    if (requestCount++ >= MaxOrderSummaryRequests)
                        return false;

                    var path = BuildOrdersPath(page, OrderSummaryPageSize, null, status, window.Start, window.End);
                    var response = await SendRequestAsync<TrendyolOrderResponse>(companyId, ApiRequest.Get(OrderModule, path), cancellationToken);

                    if (page == 0 && response?.TotalElements > MaxOrderSummaryWindowPackages && window.End - window.Start > MinOrderSummaryWindow)
                    {
                        var middle = window.Start + (window.End - window.Start) / 2;
                        windows.Push((middle, window.End));
                        windows.Push((window.Start, middle));
                        break;
                    }

                    var packages = response?.Content ?? [];
                    scan.Add(packages);

                    if (packages.Count < OrderSummaryPageSize || page + 1 >= (response?.TotalPages ?? int.MaxValue))
                        break;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Aralığı Trendyol'un kabul ettiği en uzun pencerelere böler; en eski pencere en üsttedir. Siparişlerin çoğu
    /// verildikten sonraki günlerde son hareketini görür: okuma sınırına varılırsa en çok sipariş böyle toplanmış olur.
    /// </summary>
    private static Stack<(DateTime Start, DateTime End)> BuildOrderWindows(DateTime start, DateTime end)
    {
        var windows = new Stack<(DateTime Start, DateTime End)>();

        while (start < end)
        {
            var windowStart = end - start > MaxOrderWindow ? end - MaxOrderWindow : start;
            windows.Push((windowStart, end));
            end = windowStart;
        }

        return windows;
    }

    public Task<TrendyolOrderResponse?> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(OrderNumber: orderNumber), cancellationToken);

    public Task<TrendyolOrderResponse?> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(PackageNumber: packageNumber), cancellationToken);

    // ══════════════════════════════════════════════════════════════
    // Ürün
    // ══════════════════════════════════════════════════════════════

    public Task<TrendyolProductInventoryResponse?> GetProductsInventoryAndPriceAsync(Guid companyId, TrendyolProductInventoryQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ThrowIfInvalid(ValidateInventoryQuery(query));

        return ExecuteWithLogContextAsync<TrendyolProductInventoryResponse>(companyId, ProductsInventoryToolName, ApiRequest.Get(ProductModule, BuildInventoryPath(query)), cancellationToken);
    }

    public Task<TrendyolApprovedProductResponse?> GetApprovedProductsAsync(Guid companyId, TrendyolApprovedProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ThrowIfInvalid(ValidateApprovedProductQuery(query));

        return ExecuteWithLogContextAsync<TrendyolApprovedProductResponse>(companyId, ResolveApprovedProductsToolName(query), ApiRequest.Get(ProductModule, BuildApprovedProductsPath(query)), cancellationToken);
    }

    public Task<TrendyolApprovedProductResponse?> GetApprovedProductsByProductCodeAsync(Guid companyId, string productCode, int page = 0, int size = 50, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productCode))
            throw new InvalidOperationException("productCode zorunludur.");

        return GetApprovedProductsAsync(companyId, new TrendyolApprovedProductQuery(ProductCode: productCode, Page: page, Size: size), cancellationToken);
    }

    public Task<TrendyolApprovedProductResponse?> GetApprovedProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            throw new InvalidOperationException("barcode zorunludur.");

        return GetApprovedProductsAsync(companyId, new TrendyolApprovedProductQuery(Barcode: barcode), cancellationToken);
    }

    public Task<TrendyolApprovedProductResponse?> GetApprovedProductsByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, string? dateQueryType = null, int page = 0, int size = 50, CancellationToken cancellationToken = default)
        => GetApprovedProductsAsync(
            companyId,
            new TrendyolApprovedProductQuery(StartDate: startDate, EndDate: endDate, DateQueryType: dateQueryType, Page: page, Size: size),
            cancellationToken);

    public Task<TrendyolBatchRequestResponse?> UpdatePriceAndInventoryAsync(Guid companyId, TrendyolUpdatePriceAndInventoryRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ThrowIfInvalid(ValidatePriceAndInventoryRequest(request));

        var items = request.Items!
            .Select(item => new PriceAndInventoryItemBody(item.Barcode!.Trim(), item.Quantity, item.SalePrice, item.ListPrice))
            .ToList();
        var body = JsonSerializer.Serialize(new { items }, WriteJsonOptions);

        return ExecuteWithLogContextAsync<TrendyolBatchRequestResponse>(
            companyId,
            UpdatePriceAndInventoryToolName,
            ApiRequest.WithJsonBody(HttpMethod.Post, InventoryModule, "/products/price-and-inventory", body),
            cancellationToken);
    }

    public Task<TrendyolBatchRequestResult?> GetBatchRequestResultAsync(Guid companyId, string batchRequestId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(batchRequestId))
            throw new InvalidOperationException("batchRequestId zorunludur.");

        var path = $"/products/batch-requests/{Uri.EscapeDataString(batchRequestId.Trim())}";
        return ExecuteWithLogContextAsync<TrendyolBatchRequestResult>(companyId, BatchRequestResultToolName, ApiRequest.Get(ProductModule, path), cancellationToken);
    }

    public Task<TrendyolProductBaseResponse?> GetProductBaseByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            throw new InvalidOperationException("barcode zorunludur.");

        var path = $"/product/{Uri.EscapeDataString(barcode.Trim())}";
        return ExecuteWithLogContextAsync<TrendyolProductBaseResponse>(companyId, ProductBaseToolName, ApiRequest.Get(ProductModule, path), cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Müşteri soruları
    // ══════════════════════════════════════════════════════════════

    public Task<TrendyolQuestionResponse?> GetCustomerQuestionsAsync(Guid companyId, TrendyolQuestionQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ThrowIfInvalid(ValidateQuestionQuery(query));

        return ExecuteWithLogContextAsync<TrendyolQuestionResponse>(companyId, CustomerQuestionsToolName, ApiRequest.Get(QnaModule, BuildQuestionsPath(query)), cancellationToken);
    }

    public Task<TrendyolAnswerQuestionResponse?> AnswerCustomerQuestionAsync(Guid companyId, TrendyolAnswerQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ThrowIfInvalid(ValidateAnswerRequest(request));

        var path = $"/questions/{request.QuestionId!.Value}/answers";
        var body = JsonSerializer.Serialize(new { text = request.Text!.Trim() });

        return ExecuteWithLogContextAsync<TrendyolAnswerQuestionResponse>(companyId, AnswerCustomerQuestionToolName, ApiRequest.WithJsonBody(HttpMethod.Post, QnaModule, path, body), cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // İade (claim)
    // ══════════════════════════════════════════════════════════════

    public Task<TrendyolClaimResponse?> GetClaimsAsync(Guid companyId, TrendyolClaimQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ThrowIfInvalid(ValidateClaimQuery(query));

        return ExecuteWithLogContextAsync<TrendyolClaimResponse>(companyId, ClaimsToolName, ApiRequest.Get(OrderModule, BuildClaimsPath(query)), cancellationToken);
    }

    public Task ApproveClaimItemsAsync(Guid companyId, TrendyolApproveClaimItemsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ThrowIfInvalid(ValidateApproveClaimRequest(request));

        var claimLineItemIds = request.ClaimLineItemIds!.Select(id => id.Trim()).ToList();
        var path = $"/claims/{Uri.EscapeDataString(request.ClaimId!.Trim())}/items/approve";
        var body = JsonSerializer.Serialize(new TrendyolApproveClaimItemsBody(claimLineItemIds));

        // Trendyol başarıda gövdesiz HTTP 200 döner.
        return ExecuteWithLogContextAsync<object>(companyId, ApproveClaimItemsToolName, ApiRequest.WithJsonBody(HttpMethod.Put, OrderModule, path, body), cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Fatura linki
    // ══════════════════════════════════════════════════════════════

    public Task<string?> FindInvoiceLinkErrorAsync(Guid companyId, TrendyolSendInvoiceLinkRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return RunWithLogContextAsync(companyId, SendInvoiceLinkToolName, () => FindInvoiceLinkErrorCoreAsync(companyId, request, cancellationToken));
    }

    public Task SendInvoiceLinkAsync(Guid companyId, TrendyolSendInvoiceLinkRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RunWithLogContextAsync(companyId, SendInvoiceLinkToolName, async () =>
        {
            // Onay ile gönderim arasında pakete başka yerden fatura yüklenmiş olabilir.
            ThrowIfInvalid(await FindInvoiceLinkErrorCoreAsync(companyId, request, cancellationToken));

            var body = JsonSerializer.Serialize(new TrendyolSendInvoiceLinkBody(
                request.InvoiceLink!.Trim(),
                request.ShipmentPackageId!.Value,
                request.InvoiceDate is { } invoiceDate ? ToUnixTimeMilliseconds(invoiceDate) : null,
                NullIfBlank(request.InvoiceNumber)));

            // Trendyol başarıda gövdesiz HTTP 201 döner.
            return await SendRequestAsync<object>(companyId,
                ApiRequest.WithJsonBody(HttpMethod.Post, SellerRootModule, "/seller-invoice-links", body), cancellationToken);
        });
    }

    private async Task<string?> FindInvoiceLinkErrorCoreAsync(Guid companyId, TrendyolSendInvoiceLinkRequest request, CancellationToken cancellationToken)
    {
        if (ValidateInvoiceLinkRequest(request) is { } validationError)
            return validationError;

        // Son bir ayda bulunamayan paket Trendyol'dan okunamaz; gönderime engel sayılmaz, kararı Trendyol verir.
        var package = await FindInvoicePackageAsync(companyId, request.ShipmentPackageId!.Value, cancellationToken);
        if (package is null)
            return null;

        if (!string.IsNullOrWhiteSpace(package.InvoiceLink))
            return $"{package.OrderNumber} numaralı siparişin bu paketine daha önce fatura gönderilmiş ({package.InvoiceLink.Trim()}). Trendyol paket başına tek fatura kabul eder; yeni link gönderilemez.";

        if (package.IsMicroExport == true && (string.IsNullOrWhiteSpace(request.InvoiceNumber) || request.InvoiceDate is null))
            return $"{package.OrderNumber} numaralı sipariş mikro ihracat paketi: Trendyol fatura numarası ve fatura tarihini zorunlu tutar. Kullanıcıdan iste.";

        return null;
    }

    /// <summary>
    /// Paketi bulur. Tarihsiz sorgu Trendyol'da son bir haftaya bakar (paket filtresinin bundan muaf olduğu belgelenmemiş);
    /// bulunamazsa son bir ay — servisin en uzun geriye bakışı — iki haftalık pencerelerle (son hareket tarihine göre) aranır.
    /// </summary>
    private async Task<TrendyolOrder?> FindInvoicePackageAsync(Guid companyId, long packageId, CancellationToken cancellationToken)
    {
        var path = $"/orders?shipmentPackageIds={packageId}";
        if (await FindPackageAsync(path) is { } package)
            return package;

        var windowEnd = DateTime.UtcNow;
        var oldest = windowEnd - MaxOrderLookback;
        while (windowEnd > oldest)
        {
            var windowStart = windowEnd - MaxOrderWindow > oldest ? windowEnd - MaxOrderWindow : oldest;
            package = await FindPackageAsync(
                $"{path}&startDate={ToUnixTimeMilliseconds(windowStart)}&endDate={ToUnixTimeMilliseconds(windowEnd)}");
            if (package is not null)
                return package;

            windowEnd = windowStart;
        }

        return null;

        async Task<TrendyolOrder?> FindPackageAsync(string requestPath)
        {
            var response = await SendRequestAsync<TrendyolOrderResponse>(companyId, ApiRequest.Get(OrderModule, requestPath), cancellationToken);
            return response?.Content.FirstOrDefault(order => order.ShipmentPackageId == packageId);
        }
    }

    private static string? ValidateInvoiceLinkRequest(TrendyolSendInvoiceLinkRequest request)
    {
        if (request.ShipmentPackageId is not > 0)
            return "shipmentPackageId zorunludur ve sıfırdan büyük olmalıdır.";

        if (string.IsNullOrWhiteSpace(request.InvoiceLink))
            return "invoiceLink zorunludur.";

        if (!Uri.TryCreate(request.InvoiceLink.Trim(), UriKind.Absolute, out var link)
            || (link.Scheme != Uri.UriSchemeHttps && link.Scheme != Uri.UriSchemeHttp))
            return "invoiceLink geçerli bir http / https adresi olmalıdır.";

        if (request.InvoiceDate is { } invoiceDate && ToUnixTimeMilliseconds(invoiceDate) <= 0)
            return "invoiceDate geçerli bir tarih olmalıdır.";

        return null;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ══════════════════════════════════════════════════════════════
    // Müşteri
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Trendyol'da müşteri listeleme API'si olmadığından siparişler 2 haftalık pencerelerle taranır ve
    /// müşteri ID, e-posta, ad veya telefon ile eşleşen kayıtlar profil olarak gruplanır.
    /// </summary>
    public Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, TrendyolCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!MarketplaceCustomerAggregator.HasAnyFilter(query.CustomerId, query.Email, query.Name, query.Phone))
            throw AppErrors.MarketplaceCustomerFilterRequired;

        var (startDate, endDate) = MarketplaceCustomerAggregator.ResolveDateRange(query.StartDate, query.EndDate, MaxOrderWindow);
        var maxRequests = MarketplaceCustomerAggregator.ClampMaxRequests(query.MaxRequests, MaxCustomerScanRequests);

        return RunWithLogContextAsync(companyId, CustomersToolName, () =>
            MarketplaceCustomerAggregator.ScanAsync(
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
                    var response = await SendRequestAsync<TrendyolOrderResponse>(companyId, ApiRequest.Get(OrderModule, path), ct);
                    var orders = response?.Content ?? [];
                    var hasNextPage = orders.Count >= CustomerScanPageSize && page + 1 < (response?.TotalPages ?? 0);

                    return new MarketplaceCustomerPageResult(orders.Select(ToCustomerFact).ToList(), hasNextPage);
                },
                cancellationToken));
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
            order.PackageTotalPrice,
            order.CurrencyCode,
            address is null
                ? null
                : new MarketplaceCustomerAddress(address.FullName, address.FullAddress ?? address.Address1, address.City, address.District, address.PostalCode, address.Phone));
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
    /// Router dışından (ör. controller) gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// </summary>
    private Task<T?> ExecuteWithLogContextAsync<T>(Guid companyId, string toolName, ApiRequest request, CancellationToken cancellationToken)
        => RunWithLogContextAsync(companyId, toolName, () => SendRequestAsync<T>(companyId, request, cancellationToken));

    /// <summary>
    /// Birden fazla API çağrısı yapan akışlarda da tüm isteklerin aynı tool adıyla loglanmasını sağlar.
    /// </summary>
    private async Task<T> RunWithLogContextAsync<T>(Guid companyId, string toolName, Func<Task<T>> action)
    {
        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, toolName);
            isLocalContext = true;
        }

        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Trendyol isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            throw;
        }
        finally
        {
            if (isLocalContext)
                contextAccessor.Clear();
        }
    }

    /// <summary>
    /// Credential alma, HTTP yetkilendirme, istek gönderme ve yanıtı modele çevirme adımlarını tek noktada birleştirir.
    /// Gövdesiz başarılı yanıtta default döner.
    /// </summary>
    private async Task<T?> SendRequestAsync<T>(Guid companyId, ApiRequest request, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var apiKey = credentials.Require("api_key");
        var apiSecret = credentials.Require("api_secret");
        var sellerId = credentials.Require("seller_id");

        using var client = httpClientFactory.CreateClient(MarketplaceRateLimitHandler.ClientName);
        var authHeader = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authHeader);
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"{sellerId}-SelfIntegration");

        var modulePath = string.IsNullOrEmpty(request.Module) ? string.Empty : $"{request.Module}/";
        var url = $"https://apigw.trendyol.com/integration/{modulePath}sellers/{Uri.EscapeDataString(sellerId)}{request.Path}";
        using var httpRequest = new HttpRequestMessage(request.Method, url);
        if (request.JsonBody is not null)
            httpRequest.Content = new StringContent(request.JsonBody, Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(httpRequest, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Trendyol API hata: {(int)response.StatusCode} - {content}");

        return string.IsNullOrWhiteSpace(content) ? default : JsonSerializer.Deserialize<T>(content, JsonOptions);
    }

    private static void ThrowIfInvalid(string? validationError)
    {
        if (validationError is not null)
            throw new InvalidOperationException(validationError);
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
        var pagingError = ValidatePaging(query.Page, query.Size, MaxInventoryPageSize);
        if (pagingError is not null)
            return pagingError;

        // Trendyol page × size ile en fazla 10.000 kayda izin verir; ötesi yalnızca nextPageToken ile okunur.
        if (string.IsNullOrWhiteSpace(query.NextPageToken) && (long)(query.Page + 1) * query.Size > MaxInventoryPagedResultWindow)
            return $"page × size en fazla {MaxInventoryPagedResultWindow} olabilir; daha sonraki kayıtlar için önceki yanıttaki nextPageToken'ı kullanın.";

        if (SplitBarcodes(query.Barcodes).Count > MaxInventoryBarcodes)
            return $"barcodes en fazla {MaxInventoryBarcodes} barkod içerebilir.";

        return ValidateEnumValue(query.Status, ProductStatuses, "status")
            ?? ValidateEnumValue(query.OrderByDirection, SortDirections, "orderByDirection");
    }

    private static string BuildInventoryPath(TrendyolProductInventoryQuery query)
    {
        var parts = new List<string> { $"page={query.Page}", $"size={query.Size}" };

        AddIfNotEmpty(parts, "barcode", query.Barcode);
        AddIfNotEmpty(parts, "barcodes", string.Join(",", SplitBarcodes(query.Barcodes)));
        AddIfNotEmpty(parts, "productMainId", query.ProductCode);
        AddIfNotEmpty(parts, "stockCode", query.StockCode);
        AddIfNotEmpty(parts, "contentId", query.ContentId);
        AddIfNotEmpty(parts, "status", NormalizeEnumValue(query.Status, ProductStatuses));
        AddIfNotEmpty(parts, "orderByDirection", NormalizeEnumValue(query.OrderByDirection, SortDirections));
        AddIfNotEmpty(parts, "nextPageToken", query.NextPageToken);

        return $"/products/approved/inventory-and-price?{string.Join("&", parts)}";
    }

    private static string? ValidateApprovedProductQuery(TrendyolApprovedProductQuery query)
    {
        var pagingError = ValidatePaging(query.Page, query.Size, MaxInventoryPageSize);
        if (pagingError is not null)
            return pagingError;

        if (string.IsNullOrWhiteSpace(query.NextPageToken) && (long)(query.Page + 1) * query.Size > MaxInventoryPagedResultWindow)
            return $"page × size en fazla {MaxInventoryPagedResultWindow} olabilir; daha sonraki kayıtlar için önceki yanıttaki nextPageToken'ı kullanın.";

        if (SplitBarcodes(query.Barcodes).Count > MaxInventoryBarcodes)
            return $"barcodes en fazla {MaxInventoryBarcodes} barkod içerebilir.";

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            return "startDate, endDate değerinden büyük olamaz.";

        return ValidateEnumValue(query.Status, ProductStatuses, "status")
            ?? ValidateEnumValue(query.OrderByDirection, SortDirections, "orderByDirection")
            ?? ValidateEnumValue(query.DateQueryType, ProductDateQueryTypes, "dateQueryType");
    }

    private static string ResolveApprovedProductsToolName(TrendyolApprovedProductQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Barcode) || !string.IsNullOrWhiteSpace(query.Barcodes))
            return ApprovedProductsByBarcodeToolName;

        if (!string.IsNullOrWhiteSpace(query.ProductCode))
            return ApprovedProductsByCodeToolName;

        return query.StartDate.HasValue || query.EndDate.HasValue ? ApprovedProductsByDateToolName : ApprovedProductsToolName;
    }

    private static string BuildApprovedProductsPath(TrendyolApprovedProductQuery query)
    {
        var parts = new List<string> { $"page={query.Page}", $"size={query.Size}" };

        AddIfNotEmpty(parts, "barcode", query.Barcode);
        AddIfNotEmpty(parts, "barcodes", string.Join(",", SplitBarcodes(query.Barcodes)));
        AddIfNotEmpty(parts, "productMainId", query.ProductCode);
        AddIfNotEmpty(parts, "stockCode", query.StockCode);
        AddIfNotEmpty(parts, "contentId", query.ContentId);
        AddDateIfPresent(parts, "startDate", query.StartDate);
        // Yalnızca başlangıç verilirse aralık bugüne kadar uzanır.
        AddDateIfPresent(parts, "endDate", query.EndDate ?? (query.StartDate.HasValue ? DateTime.UtcNow : null));
        AddIfNotEmpty(parts, "dateQueryType", NormalizeEnumValue(query.DateQueryType, ProductDateQueryTypes));
        AddIfNotEmpty(parts, "status", NormalizeEnumValue(query.Status, ProductStatuses));
        AddIfNotEmpty(parts, "orderByDirection", NormalizeEnumValue(query.OrderByDirection, SortDirections));
        AddIfNotEmpty(parts, "nextPageToken", query.NextPageToken);

        return $"/products/approved?{string.Join("&", parts)}";
    }

    private static List<string> SplitBarcodes(string? barcodes)
        => string.IsNullOrWhiteSpace(barcodes)
            ? []
            : barcodes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();

    private static string? ValidatePriceAndInventoryRequest(TrendyolUpdatePriceAndInventoryRequest request)
    {
        if (request.Items is null || request.Items.Count == 0)
            return "items en az bir kalem içermelidir.";

        if (request.Items.Count > MaxPriceAndInventoryItems)
            return $"items en fazla {MaxPriceAndInventoryItems} kalem içerebilir.";

        var barcodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in request.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Barcode))
                return "Her kalemde barcode zorunludur.";

            var barcode = item.Barcode.Trim();
            if (!barcodes.Add(barcode))
                return $"{barcode} barkodu birden fazla kez gönderilemez.";

            if (item.Quantity is null && item.SalePrice is null && item.ListPrice is null)
                return $"{barcode}: quantity, salePrice veya listPrice alanlarından en az biri verilmelidir.";

            if (item.Quantity is < 0 or > MaxStockQuantity)
                return $"{barcode}: quantity 0 ile {MaxStockQuantity} arasında olmalıdır.";

            if (item.SalePrice is <= 0 || item.ListPrice is <= 0)
                return $"{barcode}: fiyatlar 0'dan büyük olmalıdır.";

            if (item.SalePrice > item.ListPrice)
                return $"{barcode}: salePrice, listPrice değerinden büyük olamaz.";
        }

        return null;
    }

    /// <summary>
    /// Trendyol'a giden kalem gövdesi; null alanlar yazılmaz.
    /// </summary>
    private sealed record PriceAndInventoryItemBody(string Barcode, int? Quantity, decimal? SalePrice, decimal? ListPrice);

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
}
