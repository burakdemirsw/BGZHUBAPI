using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Microsoft.Extensions.Logging;
using TicimaxOrderService;
using ProductApi = TicimaxProductService;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// AI Sohbet için Ticimax sipariş, ödeme, yorum ve hediye çeki işlemleri. Okuma işlemlerinde servis hatası yutulmaz:
/// "kayıt yok" ile "servis hatası" ayırt edilebilmelidir.
/// </summary>
public partial class TicimaxService
{
    private const string SearchOrdersToolName = "ticimax_search_orders";
    private const string OrderStatusHistoryToolName = "ticimax_get_order_status_history";
    private const string RefundPaymentsToolName = "ticimax_get_refund_payments";
    private const string FailedPaymentsToolName = "ticimax_get_failed_payments";
    private const string ProductReviewsToolName = "ticimax_get_product_reviews";
    private const string GiftVoucherToolName = "ticimax_get_gift_voucher";
    private const string UpdateOrderStatusToolName = "ticimax_update_order_status";
    private const string SetReturnStatusToolName = "ticimax_set_return_status";
    private const string UpdateStockToolName = "ticimax_update_stock";
    private const int MaxStockUpdateItems = 20;

    /// <summary>
    /// Sohbetten atanabilen durumlar: hazırlık ve teslimat akışı. İptal, iade ve silme ödeme / stok etkilediği için
    /// bu yoldan yapılmaz.
    /// </summary>
    private static readonly HashSet<WebSiparisDurumlari> AssignableOrderStatuses =
    [
        WebSiparisDurumlari.OnayBekliyor,
        WebSiparisDurumlari.Onaylandi,
        WebSiparisDurumlari.OdemeBekliyor,
        WebSiparisDurumlari.Paketleniyor,
        WebSiparisDurumlari.TedarikEdiliyor,
        WebSiparisDurumlari.KargoyaVerildi,
        WebSiparisDurumlari.TeslimEdildi,
        WebSiparisDurumlari.TeslimEdilemedi
    ];

    /// <summary>
    /// İade talebi akışının yazabildiği iade durumları; hangisinin yazılacağını şirketin Sipariş Takip &amp; İade ayarı söyler.
    /// </summary>
    private static readonly HashSet<WebSiparisDurumlari> ReturnStatuses =
    [
        WebSiparisDurumlari.IadeTalepAlindi,
        WebSiparisDurumlari.KismiIadeTalebi,
        WebSiparisDurumlari.IadeUlastiOdemeYapilacak,
        WebSiparisDurumlari.IadeOdemeYapildi,
        WebSiparisDurumlari.KismiIadeYapildi,
        WebSiparisDurumlari.Iade
    ];

    /// <summary>
    /// Siparişleri tarih, durum ve üyeye göre sayfalı arar; en yeni sipariş önce gelir.
    /// </summary>
    public Task<List<WebSiparis>> SearchOrdersAsync(Guid companyId, TicimaxOrderSearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.TicimaxInvalidDateRange;

        if (query.Status is int status && !Enum.IsDefined(typeof(WebSiparisDurumlari), status))
            throw AppErrors.TicimaxInvalidOrderStatus(status.ToString());

        var filter = BuildSelectOrderFilter(
            new TicimaxOrderQuery(OrderNumber: query.OrderNumber, StartDate: query.StartDate, EndDate: query.EndDate), query.IncludeItems);
        if (query.OnlyIncompletePayment)
            filter.OdemeTamamlandi = 0;
        filter.SiparisDurumu = query.Status ?? -1;
        filter.UyeID = query.CustomerId is > 0 ? query.CustomerId.Value : -1;
        var paging = BuildSelectOrderPaging(new TicimaxOrderQuery(Page: query.Page, PageSize: query.PageSize));

        return ExecuteOrderServiceAsync(
            companyId,
            SearchOrdersToolName,
            query,
            async (client, webServiceCode) => await client.SelectSiparisAsync(webServiceCode, filter, paging) ?? [],
            orders => orders.Count,
            cancellationToken);
    }

    /// <summary>
    /// Siparişin durum değişiklikleri, eskiden yeniye.
    /// </summary>
    public Task<List<WebSiparisDurumLog>> GetOrderStatusHistoryAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default)
    {
        if (orderId <= 0)
            throw AppErrors.TicimaxOrderIdOrNoRequired;

        return ExecuteOrderServiceAsync(
            companyId,
            OrderStatusHistoryToolName,
            new { orderId },
            async (client, webServiceCode) =>
            {
                var response = await client.SelectSiparisDurumLogAsync(webServiceCode, new WebSiparisDurumLogFiltre { SiparisID = orderId });
                EnsureSuccess(response);
                return (response?.SiparisDurumLogList ?? []).OrderBy(log => log.Tarih).ToList();
            },
            logs => logs.Count,
            cancellationToken);
    }

    /// <summary>
    /// İade / iptal nedeniyle karta yapılan geri ödemeler, en yenisi önce.
    /// </summary>
    public Task<List<IadeOdeme>> GetRefundPaymentsAsync(Guid companyId, TicimaxRefundPaymentQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.TicimaxInvalidDateRange;

        var filter = new SelectIadeOdemeFiltre
        {
            BankaId = -1,
            SiparisId = query.OrderId is > 0 ? query.OrderId.Value : -1,
            IadeOdemeTarihiBas = query.StartDate,
            IadeOdemeTarihiSon = query.EndDate,
            IslemTip = OdemeIadeIslemTip.Hepsi,
            OdemeDurum = null
        };

        return ExecuteOrderServiceAsync(
            companyId,
            RefundPaymentsToolName,
            query,
            async (client, webServiceCode) =>
            {
                var response = await client.SelectIadeOdemeAsync(webServiceCode, filter);
                EnsureSuccess(response);
                return (response?.IadeOdemeList ?? []).OrderByDescending(payment => payment.Tarih).ToList();
            },
            payments => payments.Count,
            cancellationToken);
    }

    /// <summary>
    /// Ödeme adımında hata alan (tamamlanamayan) ödemeler, en yenisi önce.
    /// </summary>
    public Task<List<BLHataliOdeme>> GetFailedPaymentsAsync(Guid companyId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var paging = BuildSelectOrderPaging(new TicimaxOrderQuery(Page: page, PageSize: pageSize));

        return ExecuteOrderServiceAsync(
            companyId,
            FailedPaymentsToolName,
            new { page, pageSize },
            async (client, webServiceCode) => (await client.SelectHataliOdemelerAsync(webServiceCode, paging) ?? [])
                .OrderByDescending(payment => payment.Tarih)
                .ToList(),
            payments => payments.Count,
            cancellationToken);
    }

    /// <summary>
    /// Ürün kartına yazılan müşteri yorumları, en yenisi önce.
    /// </summary>
    public async Task<List<ProductApi.UrunYorum>> GetProductReviewsAsync(Guid companyId, int productCardId, CancellationToken cancellationToken = default)
    {
        if (productCardId <= 0)
            throw new ArgumentOutOfRangeException(nameof(productCardId), "productCardId 0'dan büyük olmalıdır.");

        var reviews = await ExecuteProductSelectAsync<ProductApi.UrunYorum>(
            companyId,
            ProductReviewsToolName,
            new { productCardId },
            cancellationToken,
            async (client, webServiceCode) => await client.SelectUrunYorumAsync(webServiceCode, productCardId));

        return reviews.OrderByDescending(review => review.EklemeTarihi).ToList();
    }

    /// <summary>
    /// Hediye çekini koduyla getirir; Ticimax kayıt dönmezse null.
    /// </summary>
    public async Task<WebHediyeCekiResponse?> GetGiftVoucherAsync(Guid companyId, string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw AppErrors.TicimaxGiftVoucherCodeRequired;

        var trimmedCode = code.Trim();

        return await ExecuteOrderServiceAsync<WebHediyeCekiResponse?>(
            companyId,
            GiftVoucherToolName,
            new { code = trimmedCode },
            async (client, webServiceCode) =>
            {
                var response = await client.SelectHediyeCekiAsync(webServiceCode, trimmedCode);
                EnsureSuccess(response);
                return response is null || (response.Id <= 0 && string.IsNullOrWhiteSpace(response.Code)) ? null : response;
            },
            voucher => voucher is null ? 0 : 1,
            cancellationToken);
    }

    /// <summary>
    /// Siparişin durumunu değiştirir. Sipariş önce okunur (numara verildiyse ID oradan alınır); yalnız
    /// <see cref="AssignableOrderStatuses"/> atanabilir.
    /// </summary>
    public Task<TicimaxOrderStatusUpdateResult> UpdateOrderStatusAsync(Guid companyId, TicimaxUpdateOrderStatusRequest request, CancellationToken cancellationToken = default)
    {
        var status = ValidateOrderStatusRequest(request);
        var orderNumber = request.OrderNumber?.Trim();

        return ExecuteOrderServiceAsync(
            companyId,
            UpdateOrderStatusToolName,
            request,
            async (client, webServiceCode) =>
            {
                var lookup = BuildSelectOrderFilter(
                    new TicimaxOrderQuery(OrderId: request.OrderId is > 0 ? request.OrderId : null, OrderNumber: request.OrderId is > 0 ? null : orderNumber),
                    includeDetails: false);
                var orders = await client.SelectSiparisAsync(webServiceCode, lookup, BuildSelectOrderPaging(new TicimaxOrderQuery(PageSize: 1))) ?? [];
                var order = orders.FirstOrDefault() ?? throw AppErrors.TicimaxOrderNotFoundInApi;

                var response = await client.SetSiparisDurumAsync(webServiceCode, new SetSiparisDurumRequest
                {
                    SiparisID = order.ID,
                    SiparisNo = order.SiparisNo,
                    Durum = status,
                    // Boş gönderilirse siparişteki takip bilgisi silinebilir (iade akışı da bu yüzden geri yazar); verilmeyen alan
                    // sitedeki değeriyle gider.
                    KargoTakipNo = TrimOrDefault(request.TrackingNumber, order.KargoTakipNo),
                    KargoTakipLink = TrimOrDefault(request.TrackingLink, order.KargoTakipLink),
                    MailBilgilendir = request.NotifyCustomer
                });
                EnsureSuccess(response);

                return new TicimaxOrderStatusUpdateResult(order.ID, order.SiparisNo, StatusNameOf(order), status.ToString(), request.NotifyCustomer);
            },
            _ => 1,
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<TicimaxOrderStatusUpdateResult> SetReturnStatusAsync(
        Guid companyId,
        WebSiparis order,
        WebSiparisDurumlari status,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (!ReturnStatuses.Contains(status) && !AssignableOrderStatuses.Contains(status))
            throw AppErrors.TicimaxInvalidOrderStatus(status.ToString());

        return ExecuteOrderServiceAsync(
            companyId,
            SetReturnStatusToolName,
            new { orderId = order.ID, orderNumber = order.SiparisNo, status = status.ToString() },
            async (client, webServiceCode) =>
            {
                var response = await client.SetSiparisDurumAsync(webServiceCode, new SetSiparisDurumRequest
                {
                    SiparisID = order.ID,
                    SiparisNo = order.SiparisNo,
                    Durum = status,
                    // Boş gönderilirse siparişteki takip bilgisi silinebilir; sitedeki değer geri yazılır.
                    KargoTakipNo = order.KargoTakipNo ?? string.Empty,
                    KargoTakipLink = order.KargoTakipLink ?? string.Empty,
                    MailBilgilendir = false,
                    // Talep ürünün geri geldiği anlamına gelmez: stok, mağaza iadeyi teslim alınca değişir.
                    PreventStockOperation = true
                });
                EnsureSuccess(response);

                return new TicimaxOrderStatusUpdateResult(order.ID, order.SiparisNo, StatusNameOf(order), status.ToString(), false);
            },
            _ => 1,
            cancellationToken);
    }

    /// <summary>
    /// Varyasyonları barkod / ürün koduyla bulur (tek eşleşme şart), StokAdediGuncelle ile yeni adedi yazar ve
    /// Ticimax'tan yeniden okuyarak yazılıp yazılmadığını döner. StokAdediGuncelle'nin döndürdüğü sayı belgelenmediği
    /// için sonuç ona değil, yeniden okunan stoğa bakılarak verilir.
    /// </summary>
    public async Task<List<TicimaxStockUpdateResult>> UpdateStocksAsync(Guid companyId, TicimaxUpdateStockRequest request, CancellationToken cancellationToken = default)
    {
        ValidateStockRequest(request);

        var items = request.Items!;
        var targets = new List<(TicimaxStockUpdateItem Item, string Key, TicimaxProductStockResponse Product, TicimaxVariantStockResponse Variant)>(items.Count);
        foreach (var item in items)
        {
            var key = StockItemKey(item)!;
            var (product, variant) = await ResolveStockVariantAsync(companyId, item, key, cancellationToken);
            targets.Add((item, key, product, variant));
        }

        var variants = targets
            .Select(target => new ProductApi.Varyasyon { ID = target.Variant.VariantId, StokAdedi = target.Item.Quantity!.Value })
            .ToList();

        await ExecuteProductSelectAsync<int>(
            companyId,
            UpdateStockToolName,
            request,
            cancellationToken,
            async (client, webServiceCode) => new List<int> { await client.StokAdediGuncelleAsync(webServiceCode, variants) });

        var results = new List<TicimaxStockUpdateResult>(targets.Count);
        foreach (var target in targets)
        {
            var (_, current) = await TryResolveStockVariantAsync(companyId, target.Item, cancellationToken);
            var currentQuantity = current?.VariantId == target.Variant.VariantId ? current.StockQuantity : (double?)null;
            var requested = target.Item.Quantity!.Value;

            results.Add(new TicimaxStockUpdateResult(
                target.Variant.VariantId,
                target.Product.ProductName,
                target.Variant.ProductCode,
                target.Variant.Barcode,
                target.Variant.StockQuantity,
                requested,
                currentQuantity,
                currentQuantity is double value && Math.Abs(value - requested) < 0.0001));
        }

        return results;
    }

    /// <summary>
    /// Sipariş durumu isteğinin Ticimax'a sormadan görülen hataları (sipariş belirtilmemiş, atanamayan durum); AI Sohbet'in onay
    /// kapısı da kullanır. Geçerliyse atanacak durumu döner.
    /// </summary>
    internal static WebSiparisDurumlari ValidateOrderStatusRequest(TicimaxUpdateOrderStatusRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.OrderId is not > 0 && string.IsNullOrWhiteSpace(request.OrderNumber))
            throw AppErrors.TicimaxOrderIdOrNoRequired;

        if (!TryParseOrderStatus(request.Status, out var status) || !AssignableOrderStatuses.Contains(status))
            throw AppErrors.TicimaxInvalidOrderStatus(
                $"{request.Status} (atanabilecek durumlar: {string.Join(", ", AssignableOrderStatuses)})");

        return status;
    }

    /// <summary>Stok isteğinin Ticimax'a sormadan görülen hataları (boş / fazla satır, kodsuz satır, geçersiz adet); onay kapısı da kullanır.</summary>
    internal static void ValidateStockRequest(TicimaxUpdateStockRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        if (items.Count == 0)
            throw AppErrors.TicimaxStockItemsRequired;
        if (items.Count > MaxStockUpdateItems)
            throw AppErrors.TicimaxTooManyStockItems(MaxStockUpdateItems);

        foreach (var item in items)
        {
            var key = StockItemKey(item) ?? throw AppErrors.TicimaxStockItemsRequired;
            if (item.Quantity is not >= 0)
                throw AppErrors.TicimaxInvalidStockQuantity(key);
        }
    }

    private static string? StockItemKey(TicimaxStockUpdateItem item) =>
        !string.IsNullOrWhiteSpace(item.Barcode) ? item.Barcode.Trim()
        : !string.IsNullOrWhiteSpace(item.ProductCode) ? item.ProductCode.Trim()
        : null;

    private async Task<(TicimaxProductStockResponse Product, TicimaxVariantStockResponse Variant)> ResolveStockVariantAsync(
        Guid companyId, TicimaxStockUpdateItem item, string key, CancellationToken cancellationToken)
    {
        var products = await GetStocksAsync(companyId, new TicimaxStockQuery(item.Barcode, item.ProductCode), cancellationToken);
        var matches = products
            .SelectMany(product => product.Variants.Where(variant => variant.IsMatched).Select(variant => (product, variant)))
            .ToList();

        if (matches.Count != 1)
            throw AppErrors.TicimaxVariantNotResolved(key, matches.Count);

        return matches[0];
    }

    // Doğrulama okuması: hata ya da belirsizlik sonucu bozmaz, yalnız "okunamadı" (null) sayılır.
    private async Task<(TicimaxProductStockResponse? Product, TicimaxVariantStockResponse? Variant)> TryResolveStockVariantAsync(
        Guid companyId, TicimaxStockUpdateItem item, CancellationToken cancellationToken)
    {
        try
        {
            var key = StockItemKey(item) ?? string.Empty;
            return await ResolveStockVariantAsync(companyId, item, key, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (null, null);
        }
    }

    /// <summary>Verilen değer (kırpılmış); boşsa sitedeki değer, o da yoksa boş metin.</summary>
    private static string TrimOrDefault(string? value, string? current) =>
        string.IsNullOrWhiteSpace(value) ? current ?? string.Empty : value.Trim();

    /// <summary>Siparişin şu anki durumunun WebSiparisDurumlari adı; tanımsız kodda sitenin yazdığı ad.</summary>
    private static string? StatusNameOf(WebSiparis order) =>
        Enum.IsDefined(typeof(WebSiparisDurumlari), order.Durum)
            ? ((WebSiparisDurumlari)order.Durum).ToString()
            : order.SiparisDurumu;

    /// <summary>
    /// Durum adını (KargoyaVerildi) ya da sayısını (6) WebSiparisDurumlari değerine çevirir.
    /// </summary>
    private static bool TryParseOrderStatus(string? value, out WebSiparisDurumlari status)
    {
        status = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        return Enum.TryParse(value.Trim(), ignoreCase: true, out status) && Enum.IsDefined(status);
    }

    // Ticimax hatayı istisna yerine yanıttaki IsError / ErrorMessage ile bildirir.
    private static void EnsureSuccess(WebServisResponse? response)
    {
        if (response?.IsError == true)
            throw AppErrors.TicimaxApiError(string.IsNullOrWhiteSpace(response.ErrorMessage) ? null : response.ErrorMessage);
    }

    // Sipariş servisi çağrısı: kimlik bilgisi, istemci, hata ve istek günlüğü tek yerde.
    private async Task<T> ExecuteOrderServiceAsync<T>(
        Guid companyId,
        string toolName,
        object request,
        Func<SiparisServisClient, string, Task<T>> call,
        Func<T, int> countRows,
        CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var completed = false;
        T result = default!;
        string? errorMessage = null;

        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = CreateClient(siteUrl);
            result = await call(client, webServiceCode);
            completed = true;
            return result;
        }
        catch (Exception ex) when (ex is not AppException && IsTooManyRequests(ex))
        {
            // İstek sınırı ayrı hatadır: sayfa sayfa okuyan özet bekleyip yeniden dener.
            errorMessage = ex.Message;
            logger.LogWarning("Ticimax sipariş servisi istek sınırına (429) takıldı. CompanyId={CompanyId}, Tool={ToolName}", companyId, toolName);
            throw AppErrors.TicimaxTooManyRequests;
        }
        catch (Exception ex) when (ex is AppException or InvalidOperationException or OperationCanceledException)
        {
            errorMessage = ex.Message;
            throw;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            logger.LogError(ex, "Ticimax sipariş servisi çağrısı başarısız. CompanyId={CompanyId}, Tool={ToolName}", companyId, toolName);
            throw AppErrors.TicimaxApiError(ex.Message);
        }
        finally
        {
            stopwatch.Stop();
            if (IsWrite(toolName))
                await WriteRequestLogAsync(
                    companyId,
                    toolName,
                    JsonSerializer.Serialize(request),
                    completed ? JsonSerializer.Serialize(result) : null,
                    errorMessage,
                    completed ? countRows(result) : 0,
                    completed,
                    stopwatch.ElapsedMilliseconds);
        }
    }
}
