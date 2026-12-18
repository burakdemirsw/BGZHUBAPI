using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using TicimaxOrderService;
using TicimaxProductService;
using System.Text.Json;
using CustomerApi = TicimaxCustomerService;

namespace Extension.Persistance.Concretes.Services.Website;
/// <summary>
/// Ticimax için temel select (okuma) operasyonları.
/// </summary>
public partial class TicimaxService(
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogRepository extensionRequestLogRepository,
    ILogger<TicimaxService> logger) : ITicimaxService
{
    private const string ProviderCode = "ticimax";
    private const string ProductsToolName = "ticimax_get_products";
    private const string StocksToolName = "ticimax_get_stocks";
    private const int DefaultProductPageSize = 20;
    private const int MaxProductPageSize = 100;
    private const int DefaultOrderPageSize = 25;
    private const int MaxOrderPageSize = 100;
    /// <summary>Sipariş sayarken aynı anda okunan sayfa; Ticimax kısa sürede çok istek gelince 429 döndüğü için düşük tutulur.</summary>
    private const int OrderCountParallelPages = 2;
    /// <summary>Sayımda istek sınırına (429) takılan sayfa bu süreler beklenerek yeniden istenir; hepsi dolarsa sayım hata verir.</summary>
    private static readonly TimeSpan[] OrderCountRetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)];
    /// <summary>Tek sipariş okumasında istek sınırına (429) takılınca beklenen süreler; müşteri ekranda beklediği için kısadır.</summary>
    private static readonly TimeSpan[] SingleOrderRetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)];
    private const int MaxStockLookupResults = 10;
    private const int MaxResponseLogLength = 10000;
    private const int MaxErrorLogLength = 1000;
    private const int DefaultCustomerPageSize = 20;
    private const int MaxCustomerPageSize = 100;

    /// <summary>
    /// Ticimax sipariş ID'si ile tekil siparişi getirir.
    /// </summary>
    public async Task<WebSiparis?> GetOrderByOrderIdAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default)
    {
        if (orderId <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderId), "orderId 0'dan büyük olmalıdır.");

        var orders = await ExecuteSelectSiparisAsync(companyId, new TicimaxOrderQuery(OrderId: orderId, Page: 1, PageSize: 1), cancellationToken);
        return orders.FirstOrDefault();
    }

    /// <summary>
    /// Sipariş numarası ile tekil siparişi getirir.
    /// </summary>
    public async Task<WebSiparis?> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);

        var orders = await ExecuteSelectSiparisAsync(companyId, new TicimaxOrderQuery(OrderNumber: orderNumber.Trim(), Page: 1, PageSize: 1), cancellationToken);
        return orders.FirstOrDefault();
    }

    /// <inheritdoc />
    public Task<WebSiparis?> GetOrderByOrderNumberOrThrowAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);
        return FindOrderWithDetailsOrThrowAsync(companyId, new TicimaxOrderQuery(OrderNumber: orderNumber.Trim(), Page: 1, PageSize: 1), cancellationToken);
    }

    /// <inheritdoc />
    public Task<WebSiparis?> GetOrderByOrderIdOrThrowAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default)
    {
        if (orderId <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderId), "orderId 0'dan büyük olmalıdır.");

        return FindOrderWithDetailsOrThrowAsync(companyId, new TicimaxOrderQuery(OrderId: orderId, Page: 1, PageSize: 1), cancellationToken);
    }

    /// <summary>Tek siparişi ürün ve ödeme detaylarıyla okur; istek sınırında kısa bekleyip yeniden dener, servis hatası fırlatılır.</summary>
    private async Task<WebSiparis?> FindOrderWithDetailsOrThrowAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken)
    {
        var orders = await SelectOrdersWithRetryAsync(
            companyId,
            await GetOrderConnectionAsync(companyId, cancellationToken),
            BuildSelectOrderFilter(query, includeDetails: true),
            BuildSelectOrderPaging(query),
            SingleOrderRetryDelays,
            cancellationToken);
        return orders.FirstOrDefault();
    }

    /// <summary>
    /// Siparişleri tarih aralığı ve sayfalama ile listeler; en yeni sipariş önce gelir.
    /// </summary>
    public Task<List<WebSiparis>> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.TicimaxInvalidDateRange;

        return ExecuteSelectSiparisAsync(companyId, query, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<List<WebSiparis>> GetOrdersOrThrowAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.TicimaxInvalidDateRange;

        return await SelectOrdersOrThrowAsync(
            companyId, BuildSelectOrderFilter(query, includeDetails: true), BuildSelectOrderPaging(query), cancellationToken);
    }

    /// <summary>
    /// Durumu verilen aralıkta değişen siparişleri sayfalı listeler; servis hatası fırlatılır.
    /// </summary>
    public async Task<List<WebSiparis>> GetOrdersByStatusDateAsync(Guid companyId, TicimaxOrderStatusDateQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate > query.EndDate)
            throw AppErrors.TicimaxInvalidDateRange;

        var filtre = BuildSelectOrderFilter(new TicimaxOrderQuery(), includeDetails: false);
        filtre.DurumTarihiBas = query.StartDate;
        filtre.DurumTarihiSon = query.EndDate;
        var sayfalama = BuildSelectOrderPaging(new TicimaxOrderQuery(Page: query.Page, PageSize: query.PageSize));

        return await SelectOrdersOrThrowAsync(companyId, filtre, sayfalama, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int?> CountOrdersAsync(
        Guid companyId, DateTime startDate, DateTime endDate, int maxOrders, CancellationToken cancellationToken = default)
    {
        if (startDate > endDate)
            throw AppErrors.TicimaxInvalidDateRange;

        // Sayım sürerken gelen sipariş sayfaları kaydırabilir; aynı sipariş iki kez sayılmasın diye kimlikler tutulur.
        var orderIds = new HashSet<int>();
        var maxPages = (int)Math.Ceiling(maxOrders / (double)MaxOrderPageSize);

        // Bağlantı bilgisi bir kez okunur: sayfalar aynı anda istenir, veritabanı bağlamı ise aynı anda iki sorgu çalıştıramaz.
        var connection = await GetOrderConnectionAsync(companyId, cancellationToken);

        for (var firstPage = 1; firstPage <= maxPages; firstPage += OrderCountParallelPages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var pages = await Task.WhenAll(Enumerable.Range(firstPage, OrderCountParallelPages).Select(page =>
                SelectOrderCountPageAsync(
                    companyId,
                    connection,
                    new TicimaxOrderQuery(StartDate: startDate, EndDate: endDate, Page: page, PageSize: MaxOrderPageSize),
                    cancellationToken)));

            orderIds.UnionWith(pages.SelectMany(p => p).Where(IsCountedOrder).Select(o => o.ID));

            if (pages.Any(p => p.Count < MaxOrderPageSize))
                return orderIds.Count;
        }

        return null;
    }

    /// <summary>Sayımın bir sayfası; ürün ve ödeme detayı istenmez, yalnız kimlik ve durum gerekir.</summary>
    private Task<List<WebSiparis>> SelectOrderCountPageAsync(
        Guid companyId,
        (string SiteUrl, string WebServiceCode) connection,
        TicimaxOrderQuery query,
        CancellationToken cancellationToken)
        => SelectOrdersWithRetryAsync(
            companyId,
            connection,
            BuildSelectOrderFilter(query, includeDetails: false),
            BuildSelectOrderPaging(query),
            OrderCountRetryDelays,
            cancellationToken);

    /// <summary>
    /// Sipariş okuması; istek sınırına (429) takılırsa verilen süreler beklenerek yeniden istenir, hepsi dolarsa
    /// <c>TICIMAX_023</c> fırlatılır. Diğer servis hataları beklemeden fırlatılır.
    /// </summary>
    private async Task<List<WebSiparis>> SelectOrdersWithRetryAsync(
        Guid companyId,
        (string SiteUrl, string WebServiceCode) connection,
        WebSiparisFiltre filtre,
        WebSiparisSayfalama sayfalama,
        IReadOnlyList<TimeSpan> retryDelays,
        CancellationToken cancellationToken)
    {
        foreach (var delay in retryDelays)
        {
            try
            {
                return await SelectOrdersOrThrowAsync(companyId, connection, filtre, sayfalama);
            }
            catch (AppException ex) when (ex.ErrorCode == AppErrors.TicimaxTooManyRequests.ErrorCode)
            {
                await Task.Delay(delay, cancellationToken);
            }
        }

        return await SelectOrdersOrThrowAsync(companyId, connection, filtre, sayfalama);
    }

    private static bool IsCountedOrder(WebSiparis order) =>
        (WebSiparisDurumlari)order.Durum is not (WebSiparisDurumlari.OnSiparis
            or WebSiparisDurumlari.OnayBekliyor
            or WebSiparisDurumlari.OdemeBekliyor
            or WebSiparisDurumlari.Iptal
            or WebSiparisDurumlari.Silinmis
            or WebSiparisDurumlari.TeslimOncesiIptal);

    /// <summary>
    /// Tek siparişi ID ya da numarasıyla okur; servis hatası fırlatılır.
    /// </summary>
    public async Task<WebSiparis?> FindOrderAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.OrderId is not > 0 && string.IsNullOrWhiteSpace(query.OrderNumber))
            throw new ArgumentException("Sipariş ID'si ya da numarası verilmelidir.", nameof(query));

        var single = query with { OrderNumber = query.OrderNumber?.Trim(), Page = 1, PageSize = 1 };
        var orders = await SelectOrdersOrThrowAsync(
            companyId, BuildSelectOrderFilter(single, includeDetails: false), BuildSelectOrderPaging(single), cancellationToken);
        return orders.FirstOrDefault();
    }

    // ExecuteSelectSiparisAsync'ten farklı olarak hata yutulmaz: "sipariş yok" ile "servis hatası" ayırt edilebilmeli.
    private async Task<List<WebSiparis>> SelectOrdersOrThrowAsync(
        Guid companyId,
        WebSiparisFiltre filtre,
        WebSiparisSayfalama sayfalama,
        CancellationToken cancellationToken)
        => await SelectOrdersOrThrowAsync(companyId, await GetOrderConnectionAsync(companyId, cancellationToken), filtre, sayfalama);

    private async Task<(string SiteUrl, string WebServiceCode)> GetOrderConnectionAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        return (credentials.Require("siteurl"), credentials.Require("web_service_code"));
    }

    private async Task<List<WebSiparis>> SelectOrdersOrThrowAsync(
        Guid companyId,
        (string SiteUrl, string WebServiceCode) connection,
        WebSiparisFiltre filtre,
        WebSiparisSayfalama sayfalama)
    {
        try
        {
            using var client = CreateClient(connection.SiteUrl);
            return await client.SelectSiparisAsync(connection.WebServiceCode, filtre, sayfalama) ?? [];
        }
        catch (Exception ex) when (IsTooManyRequests(ex))
        {
            logger.LogWarning("Ticimax sipariş select istek sınırına (429) takıldı. CompanyId={CompanyId}", companyId);
            throw AppErrors.TicimaxTooManyRequests;
        }
        catch (Exception ex) when (ex is not (AppException or InvalidOperationException or OperationCanceledException))
        {
            logger.LogError(ex, "Ticimax sipariş select başarısız. CompanyId={CompanyId}", companyId);
            throw AppErrors.TicimaxApiError(ex.Message);
        }
    }

    /// <summary>Ticimax kısa sürede çok istek gelince 429 döner; WCF bunu yalnız hata metninde iletir.</summary>
    private static bool IsTooManyRequests(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is System.Net.Http.HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests }
                || current.Message.Contains("(429)", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Ürün kartlarını varyasyonları (stok, fiyat) ile birlikte getirir.
    /// </summary>
    public async Task<List<TicimaxProductResponse>> GetProductsAsync(Guid companyId, TicimaxProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var products = await ExecuteProductSelectAsync(companyId, ProductsToolName, query, cancellationToken, async (client, webServiceCode) =>
            await client.SelectUrunAsync(webServiceCode, BuildProductFilter(query), BuildProductPaging(query.Page, query.PageSize)));

        return products.Select(MapToProductResponse).ToList();
    }

    /// <summary>
    /// Ürün (varyasyon stok) koduna göre ürün kartlarını tüm varyasyonlarıyla getirir.
    /// </summary>
    public Task<List<TicimaxProductResponse>> GetProductsByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(productCode);

        return GetProductsAsync(companyId, new TicimaxProductQuery(ProductCode: productCode.Trim(), PageSize: MaxProductPageSize), cancellationToken);
    }

    /// <summary>
    /// Barkoda göre ürün kartını tüm varyasyonlarıyla getirir.
    /// </summary>
    public Task<List<TicimaxProductResponse>> GetProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);

        return GetProductsAsync(companyId, new TicimaxProductQuery(Barcode: barcode.Trim(), PageSize: MaxProductPageSize), cancellationToken);
    }

    /// <summary>
    /// Düzenlenme, eklenme veya stok güncelleme tarihine göre ürün kartlarını sayfalı getirir.
    /// </summary>
    public async Task<List<TicimaxProductResponse>> GetProductsByDateRangeAsync(Guid companyId, TicimaxProductDateRangeQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate > query.EndDate)
            throw AppErrors.TicimaxInvalidDateRange;

        var filter = BuildProductFilter(new TicimaxProductQuery(IsActive: query.IsActive));
        ApplyDateRange(filter, query);

        var products = await ExecuteProductSelectAsync(companyId, ProductsToolName, query, cancellationToken, async (client, webServiceCode) =>
            await client.SelectUrunAsync(webServiceCode, filter, BuildProductPaging(query.Page, query.PageSize)));

        return products.Select(MapToProductResponse).ToList();
    }

    /// <summary>
    /// Barkod veya ürün koduna göre ürünün varyasyon bazlı stok bilgisini getirir.
    /// </summary>
    public async Task<List<TicimaxProductStockResponse>> GetStocksAsync(Guid companyId, TicimaxStockQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        // Filtresiz sorgu tüm kataloğu tarar; bilinçli olarak engellenir.
        if (!query.HasAnyFilter)
            throw new InvalidOperationException("Stok sorgusu için barkod veya ürün kodu zorunludur.");

        var barcode = query.Barcode?.Trim();
        var productCode = query.ProductCode?.Trim();

        // SelectVaryasyon ürün adını dönmediği için kart üzerinden sorgulanır; kart tüm varyasyonlarıyla gelir.
        var filter = BuildProductFilter(new TicimaxProductQuery(ProductCode: productCode, Barcode: barcode));
        var products = await ExecuteProductSelectAsync(companyId, StocksToolName, query, cancellationToken, async (client, webServiceCode) =>
            await client.SelectUrunAsync(webServiceCode, filter, BuildProductPaging(1, MaxStockLookupResults)));

        return products.Select(urun => MapToProductStockResponse(urun, barcode, productCode)).ToList();
    }

    /// <summary>
    /// Üyeleri SelectUyeler ile listeler; IncludeAddresses true ise her üye için SelectUyeAdres ayrıca çağrılır.
    /// Ürün select'te olduğu gibi servis hatası yutulmaz: "üye yok" ile "servis hatası" ayırt edilebilmelidir.
    /// </summary>
    public async Task<List<TicimaxCustomerResponse>> GetCustomersAsync(Guid companyId, TicimaxCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = CreateCustomerClient(siteUrl);
            var members = await client.SelectUyelerAsync(webServiceCode, BuildCustomerFilter(query), BuildCustomerPaging(query)) ?? [];

            var responses = new List<TicimaxCustomerResponse>(members.Length);
            foreach (var member in members)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var addresses = query.IncludeAddresses
                    ? await client.SelectUyeAdresAsync(webServiceCode, -1, member.ID) ?? []
                    : [];

                responses.Add(MapToCustomerResponse(member, addresses));
            }

            return responses;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Ticimax üye select başarısız. CompanyId={CompanyId}", companyId);
            throw AppErrors.TicimaxApiError(ex.Message);
        }
    }

    // Sipariş select'te hata yutulup boş liste döner; AI akışı kesilmez, hata loga yazılır.
    private async Task<List<WebSiparis>> ExecuteSelectSiparisAsync(
        Guid companyId,
        TicimaxOrderQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = CreateClient(siteUrl);
            var filtre = BuildSelectOrderFilter(query, includeDetails: true);
            var sayfalama = BuildSelectOrderPaging(query);

            return await client.SelectSiparisAsync(webServiceCode, filtre, sayfalama) ?? [];
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ticimax sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return [];
        }
    }

    // Sipariş select'ten farklı olarak hata yutulmaz: "ürün yok" ile "servis hatası" ayırt edilebilmeli.
    private async Task<List<T>> ExecuteProductSelectAsync<T>(
        Guid companyId,
        string toolName,
        object query,
        CancellationToken cancellationToken,
        Func<UrunServisClient, string, Task<List<T>?>> select)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        List<T>? result = null;
        string? errorMessage = null;

        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = CreateProductClient(siteUrl);
            result = await select(client, webServiceCode) ?? [];
            return result;
        }
        catch (Exception ex) when (ex is AppException or InvalidOperationException or OperationCanceledException)
        {
            errorMessage = ex.Message;
            throw;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            logger.LogError(ex, "Ticimax ürün servisi çağrısı başarısız. CompanyId={CompanyId}, Tool={ToolName}", companyId, toolName);
            throw AppErrors.TicimaxApiError(ex.Message);
        }
        finally
        {
            stopwatch.Stop();
            if (IsWrite(toolName))
                await WriteRequestLogAsync(
                    companyId,
                    toolName,
                    JsonSerializer.Serialize(query),
                    result is null ? null : JsonSerializer.Serialize(result),
                    errorMessage,
                    result?.Count ?? 0,
                    result is not null,
                    stopwatch.ElapsedMilliseconds);
        }
    }

    // Yalnız yazma işlemleri loglanır; liste / sorgu sonucu log için serileştirilmesin diye çağıran önceden bakar.
    private static bool IsWrite(string toolName) =>
        ExtensionToolTypes.FromToolName(toolName) == ExtensionToolTypes.Write;

    private async Task WriteRequestLogAsync(
        Guid companyId,
        string toolName,
        string requestPayload,
        string? responsePayload,
        string? errorMessage,
        int rowCount,
        bool isSuccess,
        long durationMs)
    {
        try
        {
            var now = DateTime.UtcNow;
            var log = new ExtensionRequestLog
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ProviderCode = ProviderCode,
                ToolName = toolName,
                RequestJson = requestPayload,
                ResponseJson = Truncate(responsePayload, MaxResponseLogLength),
                IsSuccess = isSuccess,
                ErrorMessage = Truncate(errorMessage, MaxErrorLogLength),
                RowCount = rowCount,
                DurationMs = durationMs,
                CreatedDate = now.AddMilliseconds(-durationMs),
                UpdatedDate = now
            };
            await extensionRequestLogRepository.AddAsync(log);
            await extensionRequestLogRepository.SaveChangesAsync();
        }
        catch
        {
            // Log yazılamaması asıl isteği bozmamalı.
        }
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is not null && value.Length > maxLength ? value[..maxLength] : value;

    private static string BuildEndpoint(string siteUrl, string servicePath)
    {
        var normalized = siteUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            normalized = $"https://{normalized}";

        return $"{normalized.TrimEnd('/')}/Servis/{servicePath}";
    }

    private static WebSiparisFiltre BuildSelectOrderFilter(TicimaxOrderQuery query, bool includeDetails) =>
        new()
        {
            SiparisTarihiBas = query.StartDate,
            SiparisTarihiSon = query.EndDate,
            EntegrasyonAktarildi = -1,
            EntegrasyonParams = new WebSiparisEntegrasyon { EntegrasyonParamsAktif = true },
            IptalEdilmisUrunler = true,
            OdemeDurumu = -1,
            OdemeTipi = -1,
            SiparisDurumu = -1,
            SiparisID = query.OrderId is > 0 ? query.OrderId.Value : -1,
            TedarikciID = -1,
            UyeID = -1,
            SiparisNo = query.OrderNumber ?? string.Empty,
            UrunGetir = includeDetails,
            OdemeGetir = includeDetails
        };

    private static WebSiparisSayfalama BuildSelectOrderPaging(TicimaxOrderQuery query)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? DefaultOrderPageSize : Math.Min(query.PageSize, MaxOrderPageSize);

        return new WebSiparisSayfalama
        {
            // SelectSiparis'te BaslangicIndex kaçıncı sayfa olduğudur (0'dan başlar), kaçıncı kayıt olduğu değil; kayıt sırası
            // verilince sayfalar atlanır. Ürün servisinde (BuildProductPaging) ise aynı alan kayıt sırasıdır.
            BaslangicIndex = page - 1,
            KayitSayisi = pageSize,
            SiralamaDegeri = "ID",
            SiralamaYonu = "DESC"
        };
    }

    // Ticimax int filtrelerinde -1 "tümü", 0 "filtre uygulanmaz" anlamına gelir.
    private static UrunFiltre BuildProductFilter(TicimaxProductQuery query) =>
        new()
        {
            Aktif = query.IsActive switch { true => 1, false => 0, null => -1 },
            Firsat = -1,
            Indirimli = query.IsDiscounted switch { true => 1, false => 0, null => -1 },
            Vitrin = -1,
            KasaOnuFirsatlari = -1,
            KategoriID = query.CategoryId is > 0 ? query.CategoryId.Value : 0,
            UrunKartiID = query.ProductCardId is > 0 ? query.ProductCardId.Value : 0,
            StokKodu = query.ProductCode?.Trim() ?? string.Empty,
            Barkod = query.Barcode?.Trim() ?? string.Empty
        };

    private static void ApplyDateRange(UrunFiltre filter, TicimaxProductDateRangeQuery query)
    {
        switch (query.DateField)
        {
            case TicimaxProductDateField.Created:
                filter.EklemeTarihiBaslangic = query.StartDate;
                filter.EklemeTarihiBitis = query.EndDate;
                break;
            case TicimaxProductDateField.StockUpdated:
                filter.StokGuncellemeTarihiBaslangic = query.StartDate;
                filter.StokGuncellemeTarihiBitis = query.EndDate;
                break;
            default:
                filter.DuzenlemeTarihiBaslangic = query.StartDate;
                filter.DuzenlemeTarihiBitis = query.EndDate;
                break;
        }
    }

    private static UrunSayfalama BuildProductPaging(int page, int pageSize)
    {
        var safePage = page <= 0 ? 1 : page;
        var safePageSize = pageSize <= 0 ? DefaultProductPageSize : Math.Min(pageSize, MaxProductPageSize);

        return new UrunSayfalama
        {
            BaslangicIndex = (safePage - 1) * safePageSize,
            KayitSayisi = safePageSize,
            KayitSayisinaGoreGetir = true,
            SiralamaDegeri = "ID",
            SiralamaYonu = "DESC"
        };
    }

    private static TicimaxProductResponse MapToProductResponse(UrunKarti urun) =>
        new(
            urun.ID,
            urun.UrunAdi,
            urun.Marka,
            urun.AnaKategori,
            urun.Aktif,
            urun.ToplamStokAdedi,
            urun.UrunSayfaAdresi,
            urun.EklemeTarihi,
            urun.Resimler ?? [],
            (urun.Varyasyonlar ?? []).Select(MapToVariantResponse).ToList(),
            urun.Aciklama,
            urun.AnaKategoriID);

    private static TicimaxVariantResponse MapToVariantResponse(Varyasyon varyasyon) =>
        new(
            varyasyon.ID,
            varyasyon.UrunKartiID,
            varyasyon.StokKodu,
            varyasyon.Barkod,
            varyasyon.StokAdedi,
            varyasyon.StokGuncellemeTarihi,
            varyasyon.SatisFiyati,
            varyasyon.IndirimliFiyati,
            varyasyon.PiyasaFiyati,
            varyasyon.KdvDahil,
            varyasyon.KdvOrani,
            varyasyon.ParaBirimiKodu ?? varyasyon.ParaBirimi,
            varyasyon.Aktif,
            MapToAttributes(varyasyon),
            CollectBarcodes(varyasyon),
            varyasyon.Resimler?.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r)));

    // Ana barkod, ek barkod listesi ve barkod grupları tek listede tekilleştirilir.
    private static List<string> CollectBarcodes(Varyasyon varyasyon) =>
        new[] { varyasyon.Barkod }
            .Concat(varyasyon.Barkodlar ?? [])
            .Concat((varyasyon.UrunBarkodlar ?? []).Select(b => b?.Barkod))
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static TicimaxProductStockResponse MapToProductStockResponse(UrunKarti urun, string? barcode, string? productCode) =>
        new(
            urun.ID,
            urun.UrunAdi,
            urun.Marka,
            urun.Aktif,
            urun.ToplamStokAdedi,
            (urun.Varyasyonlar ?? [])
                .Select(v => new TicimaxVariantStockResponse(
                    v.ID,
                    v.StokKodu,
                    v.Barkod,
                    v.StokAdedi,
                    v.StokAdedi > 0,
                    IsVariantMatched(v, barcode, productCode),
                    v.SatisFiyati,
                    v.IndirimliFiyati,
                    v.ParaBirimiKodu ?? v.ParaBirimi,
                    v.Aktif,
                    MapToAttributes(v)))
                .ToList());

    // Bir varyasyonun birden fazla barkodu olabilir; ek barkodlar da eşleşme sayılır.
    private static bool IsVariantMatched(Varyasyon varyasyon, string? barcode, string? productCode)
    {
        var isBarcodeMatched = string.IsNullOrEmpty(barcode)
            || string.Equals(varyasyon.Barkod?.Trim(), barcode, StringComparison.OrdinalIgnoreCase)
            || (varyasyon.Barkodlar ?? []).Any(b => string.Equals(b?.Trim(), barcode, StringComparison.OrdinalIgnoreCase));

        var isProductCodeMatched = string.IsNullOrEmpty(productCode)
            || string.Equals(varyasyon.StokKodu?.Trim(), productCode, StringComparison.OrdinalIgnoreCase);

        return isBarcodeMatched && isProductCodeMatched;
    }

    private static List<TicimaxVariantAttributeResponse> MapToAttributes(Varyasyon varyasyon) =>
        (varyasyon.Ozellikler ?? [])
            .Select(o => new TicimaxVariantAttributeResponse(o.Tanim, o.Deger, o.Tur.ToString()))
            .ToList();

    // Ticimax int filtrelerinde -1 "tümü" anlamına gelir; boş string filtre uygulanmaz demektir.
    private static CustomerApi.UyeFiltre BuildCustomerFilter(TicimaxCustomerQuery query) =>
        new()
        {
            Aktif = -1,
            AlisverisYapti = -1,
            Cinsiyet = -1,
            IlID = -1,
            IlceID = -1,
            MailIzin = -1,
            SmsIzin = -1,
            UyeID = query.CustomerId is > 0 ? query.CustomerId.Value : -1,
            Mail = query.Email?.Trim() ?? string.Empty,
            Telefon = query.Phone?.Trim() ?? string.Empty,
            MusteriKodu = query.CustomerCode?.Trim() ?? string.Empty
        };

    // UyeSayfalama, sipariş/ürün sayfalamasından farklı olarak BaslangicIndex yerine 0 tabanlı SayfaNo kullanır.
    private static CustomerApi.UyeSayfalama BuildCustomerPaging(TicimaxCustomerQuery query)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? DefaultCustomerPageSize : Math.Min(query.PageSize, MaxCustomerPageSize);

        return new CustomerApi.UyeSayfalama
        {
            SayfaNo = page - 1,
            KayitSayisi = pageSize,
            SiralamaDegeri = "ID",
            SiralamaYonu = "DESC"
        };
    }

    private static TicimaxCustomerResponse MapToCustomerResponse(CustomerApi.Uye member, CustomerApi.UyeAdres[] addresses) =>
        new(
            member.ID,
            member.Isim,
            member.Soyisim,
            member.Mail,
            member.Telefon,
            member.CepTelefonu,
            member.MusteriKodu,
            member.Aktif,
            member.Onay,
            member.Il,
            member.Ilce,
            ToNullableDate(member.DogumTarihi),
            ToNullableDate(member.UyelikTarihi),
            ToNullableDate(member.SonGirisTarihi),
            member.UyeTuru,
            member.UyelikTipi,
            member.MailIzin,
            member.SmsIzin,
            member.ParaPuan,
            addresses.Select(MapToCustomerAddressResponse).ToList());

    private static TicimaxCustomerAddressResponse MapToCustomerAddressResponse(CustomerApi.UyeAdres address) =>
        new(
            address.ID,
            address.Tanim,
            address.AliciAdi,
            address.AliciTelefon,
            address.Adres,
            address.Sehir,
            address.Ilce,
            address.PostaKodu,
            address.Ulke,
            address.FirmaAdi,
            address.IsKurumsal,
            address.VergiDairesi,
            address.VergiNo,
            address.Aktif);

    // Ticimax boş tarihleri 0001-01-01 (veya 1900 öncesi) olarak döndürür.
    private static DateTime? ToNullableDate(DateTime value) =>
        value == default || value.Year < 1900 ? null : value;

    private static CustomerApi.UyeServisClient CreateCustomerClient(string siteUrl)
    {
        var address = BuildEndpoint(siteUrl, "UyeServis.svc");
        return new CustomerApi.UyeServisClient(CreateBinding(address), new EndpointAddress(address));
    }

    private static SiparisServisClient CreateClient(string siteUrl)
    {
        var address = BuildEndpoint(siteUrl, "SiparisServis.svc");
        return new SiparisServisClient(CreateBinding(address), new EndpointAddress(address));
    }

    private static UrunServisClient CreateProductClient(string siteUrl)
    {
        var address = BuildEndpoint(siteUrl, "UrunServis.svc");
        return new UrunServisClient(CreateBinding(address), new EndpointAddress(address));
    }

    private static BasicHttpBinding CreateBinding(string address)
    {
        var binding = new BasicHttpBinding
        {
            MaxBufferSize = int.MaxValue,
            MaxReceivedMessageSize = int.MaxValue,
            ReaderQuotas = XmlDictionaryReaderQuotas.Max,
            AllowCookies = true
        };

        if (address.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            binding.Security.Mode = BasicHttpSecurityMode.Transport;

        return binding;
    }
}
