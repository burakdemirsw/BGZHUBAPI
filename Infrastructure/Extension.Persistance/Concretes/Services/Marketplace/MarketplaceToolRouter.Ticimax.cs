using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Ticimax ek tool'ları: sipariş listesi, satış özeti, durum geçmişi, ödemeler, üyeler, yorumlar,
/// hediye çeki ve sipariş durumu değiştirme.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string TicimaxCredentialHint = "Gerekli ayarlar: siteurl, web_service_code.";
    private const string TicimaxGetOrdersTool = "ticimax_get_orders";
    private const string TicimaxGetSalesSummaryTool = "ticimax_get_sales_summary";
    private const string TicimaxGetOrderStatusHistoryTool = "ticimax_get_order_status_history";
    private const string TicimaxGetCustomersTool = "ticimax_get_customers";
    private const string TicimaxGetRefundPaymentsTool = "ticimax_get_refund_payments";
    private const string TicimaxGetFailedPaymentsTool = "ticimax_get_failed_payments";
    private const string TicimaxGetProductReviewsTool = "ticimax_get_product_reviews";
    private const string TicimaxGetGiftVoucherTool = "ticimax_get_gift_voucher";
    private const string TicimaxGetProductsByDateTool = "ticimax_get_products_by_date";
    private const string TicimaxUpdateOrderStatusTool = "ticimax_update_order_status";
    private const string TicimaxUpdateStockTool = "ticimax_update_stock";

    private const int TicimaxListMaxPageSize = 100;
    private const int TicimaxSummaryPageSize = 100;
    private const int TicimaxSummaryMaxPages = 15;

    private static readonly Dictionary<WebSiparisDurumlari, string> TicimaxStatusLabels = new()
    {
        [WebSiparisDurumlari.OnSiparis] = "Ön sipariş",
        [WebSiparisDurumlari.OnayBekliyor] = "Onay bekliyor",
        [WebSiparisDurumlari.Onaylandi] = "Onaylandı",
        [WebSiparisDurumlari.OdemeBekliyor] = "Ödeme bekliyor",
        [WebSiparisDurumlari.Paketleniyor] = "Paketleniyor",
        [WebSiparisDurumlari.TedarikEdiliyor] = "Tedarik ediliyor",
        [WebSiparisDurumlari.KargoyaVerildi] = "Kargoya verildi",
        [WebSiparisDurumlari.TeslimEdildi] = "Teslim edildi",
        [WebSiparisDurumlari.Iptal] = "İptal",
        [WebSiparisDurumlari.Iade] = "İade",
        [WebSiparisDurumlari.Silinmis] = "Silinmiş",
        [WebSiparisDurumlari.IadeTalepAlindi] = "İade talebi alındı",
        [WebSiparisDurumlari.IadeUlastiOdemeYapilacak] = "İade ulaştı, ödeme yapılacak",
        [WebSiparisDurumlari.IadeOdemeYapildi] = "İade ödemesi yapıldı",
        [WebSiparisDurumlari.TeslimOncesiIptal] = "Teslim öncesi iptal",
        [WebSiparisDurumlari.IptalTalebi] = "İptal talebi",
        [WebSiparisDurumlari.KismiIadeTalebi] = "Kısmi iade talebi",
        [WebSiparisDurumlari.KismiIadeYapildi] = "Kısmi iade yapıldı",
        [WebSiparisDurumlari.TeslimEdilemedi] = "Teslim edilemedi"
    };

    /// <summary>
    /// Satış özetinde ciroya sayılmayan durumlar: ön sipariş, iptal, iade ve silinmiş.
    /// </summary>
    private static readonly HashSet<WebSiparisDurumlari> TicimaxNonRevenueStatuses =
    [
        WebSiparisDurumlari.OnSiparis,
        WebSiparisDurumlari.Iptal,
        WebSiparisDurumlari.Iade,
        WebSiparisDurumlari.Silinmis,
        WebSiparisDurumlari.IadeUlastiOdemeYapilacak,
        WebSiparisDurumlari.IadeOdemeYapildi,
        WebSiparisDurumlari.TeslimOncesiIptal
    ];

    /// <summary>
    /// Sohbetten atanabilen durumlar; TicimaxService de aynı kısıtı uygular.
    /// </summary>
    private static readonly List<string> TicimaxAssignableStatusNames =
    [
        nameof(WebSiparisDurumlari.OnayBekliyor),
        nameof(WebSiparisDurumlari.Onaylandi),
        nameof(WebSiparisDurumlari.OdemeBekliyor),
        nameof(WebSiparisDurumlari.Paketleniyor),
        nameof(WebSiparisDurumlari.TedarikEdiliyor),
        nameof(WebSiparisDurumlari.KargoyaVerildi),
        nameof(WebSiparisDurumlari.TeslimEdildi),
        nameof(WebSiparisDurumlari.TeslimEdilemedi)
    ];

    /// <summary>Siparişlerin ürün satırlarını da ister; yanıtı büyüttüğünden modele sunulmaz, dışa aktarmada kullanılır.</summary>
    internal const string TicimaxIncludeItemsArgument = "includeItems";

    private sealed record TicimaxOrderListArgs(
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        string? Status = null,
        int? CustomerId = null,
        int Page = 1,
        int PageSize = 25,
        bool IncludeItems = false);

    private sealed record TicimaxDateRangeArgs(DateTime? StartDate = null, DateTime? EndDate = null);

    private sealed record TicimaxOrderRefArgs(int? OrderId = null, string? OrderNumber = null);

    private sealed record TicimaxRefundPaymentArgs(
        int? OrderId = null,
        string? OrderNumber = null,
        DateTime? StartDate = null,
        DateTime? EndDate = null);

    private sealed record TicimaxPagingArgs(int Page = 1, int PageSize = 25);

    private sealed record TicimaxProductRefArgs(int? ProductCardId = null, string? ProductCode = null, string? Barcode = null);

    private sealed record TicimaxGiftVoucherArgs(string? Code = null);

    private sealed record TicimaxProductsByDateArgs(
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        string? DateField = null,
        bool? IsActive = null,
        int Page = 1,
        int PageSize = 50);

    private ProviderToolSet CreateTicimaxToolSet() =>
        new("ticimax",
        [
            BuildTool(TicimaxGetOrdersTool,
                "Ticimax siparişlerini tarih aralığı, durum ve üyeye göre listeler (en yeni önce). Her sipariş için numara, tarih, durum, "
                + "müşteri, tutar, kaynak ve kargo bilgisi döner; ürün satırları için ticimax_get_order_by_order_number kullan. "
                + "\"Kargoya verilmeyi bekleyenler\", \"bu müşterinin siparişleri\" gibi sorularda kullan; bir dönemde kaç sipariş olduğu "
                + "soruluyorsa ticimax_get_sales_summary kullan. hasMore=true ise sonraki sayfa vardır, toplam bilinmez.",
                TicimaxCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi başlangıcı (Türkiye saati, örn. 2026-12-01)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi bitişi; yalnız gün verilirse o gün dahil." },
                    ["status"] = new() { Type = "string", Enum = [.. Enum.GetNames<WebSiparisDurumlari>()], Description = "Sipariş durumu (opsiyonel); boşsa tümü." },
                    ["customerId"] = new() { Type = "integer", Description = "Ticimax üye ID'si (opsiyonel); ticimax_get_customers ile bulunur." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 25, en fazla 100." }
                }),
            BuildTool(TicimaxGetSalesSummaryTool,
                "Ticimax'ta verilen tarih aralığının satış özeti: sipariş adedi, brüt ciro, iptal / iade hariç net ciro, ortalama sepet, "
                + "duruma ve sipariş kaynağına göre dağılım, en çok satan 10 ürün. \"Bugün kaç sipariş geldi\", \"bu ay ne kadar sattık\", "
                + "\"en çok satan ürünler\" gibi sorularda kullan. En fazla 1.500 sipariş okunur; isTruncated=true ise aralığı daraltmasını öner.",
                TicimaxCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (zorunlu, Türkiye saati)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (zorunlu); yalnız gün verilirse o gün dahil." }
                },
                ["startDate", "endDate"]),
            BuildTool(TicimaxGetOrderStatusHistoryTool,
                "Ticimax siparişinin durum geçmişini (hangi durum, ne zaman) getirir. \"Sipariş ne zaman kargoya verildi\", "
                + "\"neden bu kadar beklemiş\" gibi sorularda kullan. orderId veya orderNumber'dan biri zorunludur.",
                TicimaxCredentialHint,
                new()
                {
                    ["orderId"] = new() { Type = "integer", Description = "Ticimax sipariş ID'si." },
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası." }
                }),
            BuildTool(TicimaxGetCustomersTool,
                "Ticimax üyelerini (müşterileri) ID, e-posta, telefon veya müşteri koduna göre arar; üyelik tarihi, son giriş, "
                + "izinler ve para puanı döner. Filtre verilmezse en yeni üyeler listelenir.",
                TicimaxCredentialHint,
                new()
                {
                    ["customerId"] = new() { Type = "integer", Description = "Ticimax üye ID'si." },
                    ["email"] = new() { Type = "string", Description = "E-posta adresi." },
                    ["phone"] = new() { Type = "string", Description = "Telefon numarası." },
                    ["customerCode"] = new() { Type = "string", Description = "Müşteri kodu." },
                    ["includeAddresses"] = new() { Type = "boolean", Description = "true ise kayıtlı adresler de getirilir (yavaştır)." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 20, en fazla 100." }
                }),
            BuildTool(TicimaxGetRefundPaymentsTool,
                "Ticimax'ta iptal / iade nedeniyle müşteriye yapılan geri ödemeleri (tarih, tutar, durum) listeler. "
                + "\"Bu siparişin parası iade edildi mi\" ya da tarih aralığındaki iadeler için kullan.",
                TicimaxCredentialHint,
                new()
                {
                    ["orderId"] = new() { Type = "integer", Description = "Ticimax sipariş ID'si (opsiyonel)." },
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (opsiyonel)." },
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Geri ödeme tarihi başlangıcı (opsiyonel)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Geri ödeme tarihi bitişi (opsiyonel)." }
                }),
            BuildTool(TicimaxGetFailedPaymentsTool,
                "Ticimax'ta ödeme adımında hata alan (tamamlanamayan) ödemeleri listeler: tarih, müşteri, tutar, banka, taksit ve "
                + "hata mesajı. \"Ödeme yapamayan müşteriler\", \"kart hataları\" gibi sorularda kullan.",
                TicimaxCredentialHint,
                new()
                {
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 25, en fazla 100." }
                }),
            BuildTool(TicimaxGetProductReviewsTool,
                "Ticimax'ta bir ürüne yazılan müşteri yorumlarını getirir (en yeni önce). productCardId, productCode veya barcode'dan biri zorunludur.",
                TicimaxCredentialHint,
                new()
                {
                    ["productCardId"] = new() { Type = "integer", Description = "Ürün kartı ID'si." },
                    ["productCode"] = new() { Type = "string", Description = "Ürün (stok) kodu." },
                    ["barcode"] = new() { Type = "string", Description = "Barkod." }
                }),
            BuildTool(TicimaxGetGiftVoucherTool,
                "Ticimax hediye çekini koduyla sorgular: indirim değeri, geçerlilik tarihleri, kalan kullanım, en az sepet tutarı.",
                TicimaxCredentialHint,
                new()
                {
                    ["code"] = new() { Type = "string", Description = "Hediye çeki kodu (zorunlu)." }
                },
                ["code"]),
            BuildTool(TicimaxGetProductsByDateTool,
                "Ticimax'ta tarih aralığında eklenen, düzenlenen ya da stoğu değişen ürün kartlarını listeler. \"Bu hafta eklenen ürünler\", "
                + "\"dün stoğu değişenler\" gibi sorularda kullan.",
                TicimaxCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (zorunlu)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (zorunlu); yalnız gün verilirse o gün dahil." },
                    ["dateField"] = new() { Type = "string", Enum = ["modified", "created", "stockUpdated"], Description = "Hangi tarih: modified (düzenlenme, varsayılan), created (eklenme), stockUpdated (stok güncelleme)." },
                    ["isActive"] = new() { Type = "boolean", Description = "Yalnız aktif (true) / pasif (false) ürünler; boşsa tümü." },
                    ["page"] = new() { Type = "integer", Description = "Sayfa numarası. Varsayılan 1." },
                    ["pageSize"] = new() { Type = "integer", Description = "Sayfa boyutu. Varsayılan 50, en fazla 100." }
                },
                ["startDate", "endDate"]),
            BuildTool(TicimaxUpdateOrderStatusTool,
                "Ticimax siparişinin durumunu değiştirir; istenirse kargo takip numarası / bağlantısı yazar ve müşteriye durum e-postası "
                + "gönderir. Bu bir yazma işlemidir ve müşterinin gördüğü sipariş durumunu değiştirir: önce siparişi göster, yalnızca "
                + "kullanıcı siparişi, yeni durumu ve e-posta gidip gitmeyeceğini açıkça onayladıktan sonra çağır. İptal ve iade bu "
                + "araçla yapılamaz.",
                TicimaxCredentialHint,
                new()
                {
                    ["orderId"] = new() { Type = "integer", Description = "Ticimax sipariş ID'si." },
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (orderId yoksa)." },
                    ["status"] = new() { Type = "string", Enum = TicimaxAssignableStatusNames, Description = "Yeni durum (zorunlu)." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel, kargoya verildiğinde)." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel)." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise müşteriye durum e-postası gider. Varsayılan false." }
                },
                ["status"]),
            BuildTool(TicimaxUpdateStockTool,
                "Ticimax'ta ürün varyasyonlarının stok adedini günceller (tek seferde en fazla 20 varyasyon); güncellemeden sonra stok "
                + "yeniden okunur, isApplied=false olan satırı kullanıcıya bildir. quantity eklenecek miktar değil, yeni toplam stoktur. "
                + "Bu bir yazma işlemidir ve sitedeki satılabilir stoğu değiştirir: önce ticimax_get_stocks ile mevcut stoğu göster, "
                + "yalnızca kullanıcı ürünleri ve yeni adetleri açıkça onayladıktan sonra çağır. Ürün kodu birden çok varyasyona "
                + "uyuyorsa barkod kullan.",
                TicimaxCredentialHint,
                new()
                {
                    ["items"] = new()
                    {
                        Type = "array",
                        Description = "Güncellenecek varyasyonlar.",
                        Items = new()
                        {
                            Type = "object",
                            Properties = new()
                            {
                                ["barcode"] = new() { Type = "string", Description = "Varyasyon barkodu (tercih edilir)." },
                                ["productCode"] = new() { Type = "string", Description = "Varyasyon stok kodu (barkod yoksa)." },
                                ["quantity"] = new() { Type = "number", Description = "Yeni toplam stok adedi (0 veya üzeri)." }
                            },
                            Required = ["quantity"]
                        }
                    }
                },
                ["items"])
        ],
        ExecuteTicimaxExtraToolAsync);


    private Task<MarketplaceToolResult> ExecuteTicimaxExtraToolAsync(Guid companyId, string toolName, string payload, CancellationToken cancellationToken)
    {
        const string provider = "ticimax";

        if (toolName.Equals(TicimaxGetOrdersTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxOrderListArgs>(payload) ?? new TicimaxOrderListArgs();
            return ExecuteTypedAsync(provider, TicimaxGetOrdersTool,
                () => GetTicimaxOrderListAsync(companyId, args, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(TicimaxGetSalesSummaryTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxDateRangeArgs>(payload) ?? new TicimaxDateRangeArgs();
            return ExecuteTypedAsync(provider, TicimaxGetSalesSummaryTool,
                () => GetTicimaxSalesSummaryAsync(companyId, args, cancellationToken), r => r.OrderCount);
        }

        if (toolName.Equals(TicimaxGetOrderStatusHistoryTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxOrderRefArgs>(payload) ?? new TicimaxOrderRefArgs();
            return ExecuteTypedAsync(provider, TicimaxGetOrderStatusHistoryTool,
                () => GetTicimaxOrderStatusHistoryAsync(companyId, args, cancellationToken), r => r.History.Count);
        }

        if (toolName.Equals(TicimaxGetCustomersTool, StringComparison.OrdinalIgnoreCase))
        {
            var query = DeserializeOrDefault<TicimaxCustomerQuery>(payload) ?? new TicimaxCustomerQuery();
            return ExecuteTypedAsync(provider, TicimaxGetCustomersTool,
                () => _ticimaxService.GetCustomersAsync(companyId, query, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(TicimaxGetRefundPaymentsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxRefundPaymentArgs>(payload) ?? new TicimaxRefundPaymentArgs();
            return ExecuteTypedAsync(provider, TicimaxGetRefundPaymentsTool,
                () => GetTicimaxRefundPaymentsAsync(companyId, args, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(TicimaxGetFailedPaymentsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxPagingArgs>(payload) ?? new TicimaxPagingArgs();
            return ExecuteTypedAsync(provider, TicimaxGetFailedPaymentsTool,
                () => GetTicimaxFailedPaymentsAsync(companyId, args, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(TicimaxGetProductReviewsTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxProductRefArgs>(payload) ?? new TicimaxProductRefArgs();
            return ExecuteTypedAsync(provider, TicimaxGetProductReviewsTool,
                () => GetTicimaxProductReviewsAsync(companyId, args, cancellationToken), r => r.ReviewCount);
        }

        if (toolName.Equals(TicimaxGetGiftVoucherTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxGiftVoucherArgs>(payload) ?? new TicimaxGiftVoucherArgs();
            return ExecuteTypedAsync(provider, TicimaxGetGiftVoucherTool,
                () => GetTicimaxGiftVoucherAsync(companyId, args, cancellationToken), r => r.Found ? 1 : 0);
        }

        if (toolName.Equals(TicimaxGetProductsByDateTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxProductsByDateArgs>(payload) ?? new TicimaxProductsByDateArgs();
            return ExecuteTypedAsync(provider, TicimaxGetProductsByDateTool,
                () => GetTicimaxProductsByDateAsync(companyId, args, cancellationToken), r => r.Count);
        }

        if (toolName.Equals(TicimaxUpdateOrderStatusTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<TicimaxUpdateOrderStatusRequest>(payload) ?? new TicimaxUpdateOrderStatusRequest();
            return ExecuteTypedAsync(provider, TicimaxUpdateOrderStatusTool,
                () => _ticimaxService.UpdateOrderStatusAsync(companyId, request, cancellationToken), _ => 1);
        }

        if (toolName.Equals(TicimaxUpdateStockTool, StringComparison.OrdinalIgnoreCase))
        {
            var request = DeserializeOrDefault<TicimaxUpdateStockRequest>(payload) ?? new TicimaxUpdateStockRequest();
            return ExecuteTypedAsync(provider, TicimaxUpdateStockTool,
                () => _ticimaxService.UpdateStocksAsync(companyId, request, cancellationToken), r => r.Count);
        }

        return Task.FromResult(MarketplaceToolResult.Fail(provider, toolName, "Desteklenmeyen Ticimax tool'u."));
    }

    private async Task<TicimaxOrderListResult> GetTicimaxOrderListAsync(Guid companyId, TicimaxOrderListArgs args, CancellationToken cancellationToken)
    {
        int? status = null;
        if (!string.IsNullOrWhiteSpace(args.Status))
        {
            if (!Enum.TryParse<WebSiparisDurumlari>(args.Status.Trim(), ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                throw AppErrors.TicimaxInvalidOrderStatus(args.Status);
            status = (int)parsed;
        }

        var page = Math.Max(1, args.Page);
        var pageSize = ClampTicimaxPageSize(args.PageSize, 25);
        var orders = await _ticimaxService.SearchOrdersAsync(companyId, new TicimaxOrderSearchQuery(
            ToTicimaxTime(args.StartDate),
            ToTicimaxInclusiveEnd(args.EndDate),
            status,
            args.CustomerId,
            IncludeItems: args.IncludeItems,
            Page: page,
            PageSize: pageSize), cancellationToken);

        var items = orders.Select(order => new TicimaxOrderListItem(
            order.ID,
            order.SiparisNo,
            order.SiparisTarihi,
            TicimaxStatusName(order.Durum),
            TicimaxStatusLabel(order.Durum, order.SiparisDurumu),
            order.AdiSoyadi,
            order.UyeID > 0 ? order.UyeID : null,
            TicimaxOrderTotal(order),
            order.ParaBirimi,
            NullIfBlank(order.SiparisKaynagi),
            NullIfBlank(order.PaketlemeDurumu),
            NullIfBlank(order.KargoFirmaTanim),
            NullIfBlank(order.KargoTakipNo),
            args.IncludeItems ? (order.Urunler ?? []).Select(MapTicimaxOrderLine).ToList() : null)).ToList();

        return new TicimaxOrderListResult(page, pageSize, items.Count, items.Count == pageSize, items);
    }

    // Sayfa sayfa okunur; ürün satırları en çok satanlar için gerekir. Üst sınıra varılırsa IsTruncated işaretlenir.
    private async Task<TicimaxSalesSummary> GetTicimaxSalesSummaryAsync(Guid companyId, TicimaxDateRangeArgs args, CancellationToken cancellationToken)
    {
        if (args.StartDate is null || args.EndDate is null)
            throw AppErrors.TicimaxDateRangeRequired;

        var start = ToTicimaxTime(args.StartDate)!.Value;
        var end = ToTicimaxInclusiveEnd(args.EndDate)!.Value;
        var orders = new List<WebSiparis>();
        var isTruncated = false;

        for (var page = 1; ; page++)
        {
            var batch = await _ticimaxService.SearchOrdersAsync(companyId,
                new TicimaxOrderSearchQuery(start, end, IncludeItems: true, Page: page, PageSize: TicimaxSummaryPageSize), cancellationToken);
            orders.AddRange(batch);

            if (batch.Count < TicimaxSummaryPageSize)
                break;
            if (page == TicimaxSummaryMaxPages)
            {
                isTruncated = true;
                break;
            }
        }

        bool IsRevenue(WebSiparis order) =>
            !Enum.IsDefined(typeof(WebSiparisDurumlari), order.Durum) || !TicimaxNonRevenueStatuses.Contains((WebSiparisDurumlari)order.Durum);

        var revenueOrders = orders.Where(IsRevenue).ToList();
        var lostOrders = orders.Where(order => order.Durum != (int)WebSiparisDurumlari.OnSiparis && !IsRevenue(order)).ToList();
        var netTotal = Round2(revenueOrders.Sum(TicimaxOrderTotal));

        var topProducts = revenueOrders
            .SelectMany(order => (order.Urunler ?? []).Select(line => (order.ID, line)))
            .GroupBy(x => string.IsNullOrWhiteSpace(x.line.StokKodu) ? x.line.UrunAdi ?? string.Empty : x.line.StokKodu.Trim())
            .Select(group => new TicimaxTopProduct(
                group.First().line.UrunAdi,
                NullIfBlank(group.First().line.StokKodu),
                group.Sum(x => x.line.Adet),
                Round2(group.Sum(x => x.line.Tutar * (1 + x.line.KdvOrani / 100d) * x.line.Adet)),
                group.Select(x => x.ID).Distinct().Count()))
            .OrderByDescending(product => product.Quantity)
            .ThenByDescending(product => product.Revenue)
            .Take(10)
            .ToList();

        return new TicimaxSalesSummary(
            start,
            end,
            orders.Count,
            isTruncated,
            Round2(orders.Sum(TicimaxOrderTotal)),
            revenueOrders.Count,
            netTotal,
            revenueOrders.Count == 0 ? 0 : Round2(netTotal / revenueOrders.Count),
            lostOrders.Count,
            Round2(lostOrders.Sum(TicimaxOrderTotal)),
            orders.Select(order => order.ParaBirimi).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList(),
            orders
                .GroupBy(order => TicimaxStatusLabel(order.Durum, order.SiparisDurumu) ?? "Bilinmiyor")
                .Select(group => new TicimaxSummaryGroup(group.Key, group.Count(), Round2(group.Sum(TicimaxOrderTotal))))
                .OrderByDescending(group => group.Count)
                .ToList(),
            orders
                .GroupBy(order => NullIfBlank(order.SiparisKaynagi) ?? "Belirtilmemiş")
                .Select(group => new TicimaxSummaryGroup(group.Key, group.Count(), Round2(group.Sum(TicimaxOrderTotal))))
                .OrderByDescending(group => group.Count)
                .ToList(),
            topProducts,
            "Tutarlar KDV ve kargo dahil sipariş toplamıdır. Net ciroya ön sipariş, iptal, iade ve silinmiş siparişler sayılmaz; "
            + "en çok satanlar bu net siparişlerden, satır tutarı KDV dahil hesaplanır.");
    }

    private async Task<TicimaxOrderStatusHistory> GetTicimaxOrderStatusHistoryAsync(Guid companyId, TicimaxOrderRefArgs args, CancellationToken cancellationToken)
    {
        var order = await FindTicimaxOrderAsync(companyId, args.OrderId, args.OrderNumber, cancellationToken);
        var logs = await _ticimaxService.GetOrderStatusHistoryAsync(companyId, order.ID, cancellationToken);

        return new TicimaxOrderStatusHistory(
            order.ID,
            order.SiparisNo,
            TicimaxStatusLabel(order.Durum, order.SiparisDurumu),
            logs.Select(log => new TicimaxStatusHistoryItem(
                log.Tarih,
                log.Durum.ToString(),
                TicimaxStatusLabels.GetValueOrDefault(log.Durum, log.Durum.ToString()))).ToList());
    }

    private async Task<List<TicimaxRefundPaymentItem>> GetTicimaxRefundPaymentsAsync(Guid companyId, TicimaxRefundPaymentArgs args, CancellationToken cancellationToken)
    {
        int? orderId = args.OrderId is > 0 ? args.OrderId : null;
        if (orderId is null && !string.IsNullOrWhiteSpace(args.OrderNumber))
            orderId = (await FindTicimaxOrderAsync(companyId, null, args.OrderNumber, cancellationToken)).ID;

        var payments = await _ticimaxService.GetRefundPaymentsAsync(companyId,
            new TicimaxRefundPaymentQuery(orderId, ToTicimaxTime(args.StartDate), ToTicimaxInclusiveEnd(args.EndDate)), cancellationToken);

        return payments.Select(payment => new TicimaxRefundPaymentItem(
            payment.SiparisId,
            payment.Tarih,
            payment.Tutar,
            payment.ParaBirimi,
            payment.Durum.ToString(),
            payment.IslemTip switch
            {
                (int)OdemeIadeIslemTip.IptalEdilmis => "İptal",
                (int)OdemeIadeIslemTip.IadeEdilmis => "İade",
                _ => "Diğer"
            },
            (payment.SiparisUrunBilgisi ?? []).Sum(line => line.Adet))).ToList();
    }

    private async Task<List<TicimaxFailedPaymentItem>> GetTicimaxFailedPaymentsAsync(Guid companyId, TicimaxPagingArgs args, CancellationToken cancellationToken)
    {
        var payments = await _ticimaxService.GetFailedPaymentsAsync(companyId, Math.Max(1, args.Page), ClampTicimaxPageSize(args.PageSize, 25), cancellationToken);

        return payments.Select(payment => new TicimaxFailedPaymentItem(
            payment.Tarih,
            payment.SiparisID > 0 ? payment.SiparisID : null,
            payment.UyeAdi,
            payment.Tutar,
            NullIfBlank(payment.Banka),
            payment.TaksitSayisi,
            NullIfBlank(payment.Hata))).ToList();
    }

    private async Task<TicimaxProductReviews> GetTicimaxProductReviewsAsync(Guid companyId, TicimaxProductRefArgs args, CancellationToken cancellationToken)
    {
        var productCardId = args.ProductCardId is > 0 ? args.ProductCardId.Value : 0;
        string? productName = null;

        if (productCardId == 0)
        {
            var products = !string.IsNullOrWhiteSpace(args.Barcode)
                ? await _ticimaxService.GetProductsByBarcodeAsync(companyId, args.Barcode, cancellationToken)
                : !string.IsNullOrWhiteSpace(args.ProductCode)
                    ? await _ticimaxService.GetProductsByProductCodeAsync(companyId, args.ProductCode, cancellationToken)
                    : throw AppErrors.TicimaxProductNotFound;

            var product = products.FirstOrDefault() ?? throw AppErrors.TicimaxProductNotFound;
            productCardId = product.Id;
            productName = product.Name;
        }

        var reviews = await _ticimaxService.GetProductReviewsAsync(companyId, productCardId, cancellationToken);

        return new TicimaxProductReviews(
            productCardId,
            productName ?? reviews.Select(review => review.UrunAdi).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)),
            reviews.Count,
            reviews.Select(review => new TicimaxReviewItem(review.EklemeTarihi, NullIfBlank(review.Isim), review.Mesaj)).ToList());
    }

    private async Task<TicimaxGiftVoucherInfo> GetTicimaxGiftVoucherAsync(Guid companyId, TicimaxGiftVoucherArgs args, CancellationToken cancellationToken)
    {
        var voucher = await _ticimaxService.GetGiftVoucherAsync(companyId, args.Code ?? string.Empty, cancellationToken);
        if (voucher is null)
            return new TicimaxGiftVoucherInfo(false, args.Code?.Trim(), null, null, null, null, null, null, null, null, null);

        var endDate = ToNullableTicimaxDate(voucher.EndDate);
        return new TicimaxGiftVoucherInfo(
            true,
            voucher.Code,
            voucher.DiscountValue,
            ToNullableTicimaxDate(voucher.StartDate),
            endDate,
            endDate is not null && endDate < DateTime.Now,
            voucher.Quantity,
            voucher.RemainingUse,
            NullIfBlank(voucher.MinProductAmount),
            voucher.IsWebActive,
            voucher.IsMobileActive || voucher.IsAndroidActive || voucher.IsIOSActive);
    }

    private async Task<List<TicimaxProductListItem>> GetTicimaxProductsByDateAsync(Guid companyId, TicimaxProductsByDateArgs args, CancellationToken cancellationToken)
    {
        if (args.StartDate is null || args.EndDate is null)
            throw AppErrors.TicimaxDateRangeRequired;

        var dateField = args.DateField?.Trim().ToLowerInvariant() switch
        {
            "created" => TicimaxProductDateField.Created,
            "stockupdated" => TicimaxProductDateField.StockUpdated,
            _ => TicimaxProductDateField.Modified
        };

        var products = await _ticimaxService.GetProductsByDateRangeAsync(companyId, new TicimaxProductDateRangeQuery(
            ToTicimaxTime(args.StartDate)!.Value,
            ToTicimaxInclusiveEnd(args.EndDate)!.Value,
            dateField,
            args.IsActive,
            Math.Max(1, args.Page),
            ClampTicimaxPageSize(args.PageSize, 50)), cancellationToken);

        return products.Select(product =>
        {
            var prices = product.Variants
                .Select(variant => variant.DiscountedPrice > 0 ? variant.DiscountedPrice : variant.SalePrice)
                .Where(price => price > 0)
                .ToList();

            return new TicimaxProductListItem(
                product.Id,
                product.Name,
                NullIfBlank(product.Brand),
                NullIfBlank(product.MainCategory),
                product.IsActive,
                product.TotalStock,
                product.CreatedDate,
                product.Variants.Count,
                prices.Count == 0 ? null : prices.Min(),
                prices.Count == 0 ? null : prices.Max(),
                NullIfBlank(product.Url));
        }).ToList();
    }

    private async Task<WebSiparis> FindTicimaxOrderAsync(Guid companyId, int? orderId, string? orderNumber, CancellationToken cancellationToken)
    {
        WebSiparis? order;
        if (orderId is > 0)
            order = await _ticimaxService.GetOrderByOrderIdAsync(companyId, orderId.Value, cancellationToken);
        else if (!string.IsNullOrWhiteSpace(orderNumber))
            order = await _ticimaxService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken);
        else
            throw AppErrors.TicimaxOrderIdOrNoRequired;

        return order ?? throw AppErrors.TicimaxOrderNotFoundInApi;
    }

    /// <summary>
    /// Siparişin ödenecek genel toplamı: Ticimax'ın genel toplamı, gelmezse KDV hariç tutar + KDV + kargo.
    /// </summary>
    private static double TicimaxOrderTotal(WebSiparis order) =>
        order.SiparisToplamTutari > 0
            ? order.SiparisToplamTutari
            : Math.Round(order.ToplamTutar + order.ToplamKdv + order.KargoTutari, 2, MidpointRounding.AwayFromZero);

    // Birim fiyat KDV dahildir; satış özetindeki satır tutarıyla aynı hesap.
    private static TicimaxOrderListLine MapTicimaxOrderLine(WebSiparisUrun line) => new(
        NullIfBlank(line.UrunAdi),
        NullIfBlank(line.StokKodu),
        NullIfBlank(line.Barkod),
        line.Adet,
        Round2(line.Tutar * (1 + line.KdvOrani / 100d)));

    private static string? TicimaxStatusName(int status) =>
        Enum.IsDefined(typeof(WebSiparisDurumlari), status) ? ((WebSiparisDurumlari)status).ToString() : null;

    private static string? TicimaxStatusLabel(int status, string? fallback) =>
        Enum.IsDefined(typeof(WebSiparisDurumlari), status) && TicimaxStatusLabels.TryGetValue((WebSiparisDurumlari)status, out var label)
            ? label
            : NullIfBlank(fallback);

    private static int ClampTicimaxPageSize(int pageSize, int defaultSize) =>
        pageSize <= 0 ? defaultSize : Math.Min(pageSize, TicimaxListMaxPageSize);

    // Ticimax Türkiye saatiyle çalışır: UTC gelen tarih Türkiye saatine (UTC+3, yaz saati yok) çevrilir.
    private static DateTime? ToTicimaxTime(DateTime? value) =>
        value is not { } date ? null
        : date.Kind == DateTimeKind.Utc ? DateTime.SpecifyKind(date.AddHours(3), DateTimeKind.Unspecified)
        : DateTime.SpecifyKind(date, DateTimeKind.Unspecified);

    // Yalnız gün verilen bitiş tarihi o günü de kapsar.
    private static DateTime? ToTicimaxInclusiveEnd(DateTime? value) =>
        ToTicimaxTime(value) is not { } date ? null
        : date.TimeOfDay == TimeSpan.Zero ? date.AddDays(1).AddSeconds(-1)
        : date;

    // Ticimax boş tarihleri 0001-01-01 (ya da 1900 öncesi) döndürür.
    private static DateTime? ToNullableTicimaxDate(DateTime value) =>
        value == default || value.Year < 1900 ? null : value;

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed record TicimaxOrderListResult(int Page, int PageSize, int Count, bool HasMore, List<TicimaxOrderListItem> Orders);

    private sealed record TicimaxOrderListItem(
        int OrderId,
        string? OrderNumber,
        DateTime OrderDate,
        string? Status,
        string? StatusLabel,
        string? CustomerName,
        int? CustomerId,
        double Total,
        string? Currency,
        string? Source,
        string? PackagingStatus,
        string? CargoCompany,
        string? TrackingNumber,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<TicimaxOrderListLine>? Items = null);

    private sealed record TicimaxOrderListLine(string? ProductName, string? StockCode, string? Barcode, double Quantity, double UnitPrice);

    private sealed record TicimaxSalesSummary(
        DateTime StartDate,
        DateTime EndDate,
        int OrderCount,
        bool IsTruncated,
        double GrossTotal,
        int NetOrderCount,
        double NetTotal,
        double AverageBasket,
        int CancelledOrReturnedCount,
        double CancelledOrReturnedTotal,
        List<string> Currencies,
        List<TicimaxSummaryGroup> ByStatus,
        List<TicimaxSummaryGroup> BySource,
        List<TicimaxTopProduct> TopProducts,
        string Note);

    private sealed record TicimaxSummaryGroup(string Name, int Count, double Total);

    private sealed record TicimaxTopProduct(string? Name, string? StockCode, double Quantity, double Revenue, int OrderCount);

    private sealed record TicimaxOrderStatusHistory(int OrderId, string? OrderNumber, string? CurrentStatus, List<TicimaxStatusHistoryItem> History);

    private sealed record TicimaxStatusHistoryItem(DateTime Date, string Status, string StatusLabel);

    private sealed record TicimaxRefundPaymentItem(int OrderId, DateTime Date, double Amount, string? Currency, string PaymentStatus, string Operation, double ItemQuantity);

    private sealed record TicimaxFailedPaymentItem(DateTime Date, int? OrderId, string? CustomerName, double Amount, string? Bank, int Installments, string? Error);

    private sealed record TicimaxProductReviews(int ProductCardId, string? ProductName, int ReviewCount, List<TicimaxReviewItem> Reviews);

    private sealed record TicimaxReviewItem(DateTime Date, string? Name, string? Message);

    private sealed record TicimaxGiftVoucherInfo(
        bool Found,
        string? Code,
        string? DiscountValue,
        DateTime? StartDate,
        DateTime? EndDate,
        bool? IsExpired,
        int? Quantity,
        int? RemainingUse,
        string? MinProductAmount,
        bool? IsWebActive,
        bool? IsMobileActive);

    private sealed record TicimaxProductListItem(
        int ProductCardId,
        string? Name,
        string? Brand,
        string? Category,
        bool IsActive,
        double TotalStock,
        DateTime CreatedDate,
        int VariantCount,
        double? MinPrice,
        double? MaxPrice,
        string? Url);
}
