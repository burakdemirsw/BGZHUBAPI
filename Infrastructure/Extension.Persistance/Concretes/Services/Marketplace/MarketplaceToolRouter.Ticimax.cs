using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Persistance.Concretes.Services.Website;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// AI Sohbet için Ticimax ek tool'ları: sipariş listesi, satış özeti, siparişlerdeki ürünler, durum geçmişi, ödemeler,
/// üyeler, yorumlar, hediye çeki ve sipariş durumu değiştirme.
/// </summary>
public partial class MarketplaceToolRouter
{
    private const string TicimaxCredentialHint = "Gerekli ayarlar: siteurl, web_service_code.";
    private const string TicimaxGetOrdersTool = "ticimax_get_orders";
    private const string TicimaxGetSalesSummaryTool = "ticimax_get_sales_summary";
    private const string TicimaxGetOrderProductSummaryTool = "ticimax_get_order_product_summary";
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

    /// <summary>Özet sayfası istek sınırına (429) takılınca beklenen süreler (sipariş sayımıyla aynı).</summary>
    private static readonly TimeSpan[] TicimaxSummaryRetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)];

    // Ürün toplamında listelenen en çok ürün, satırdaki en çok sipariş numarası ve stok kodu
    private const int TicimaxProductSummaryMaxProducts = 100;
    private const int TicimaxProductSummaryMaxOrderNumbers = 20;
    private const int TicimaxProductSummaryMaxStockCodes = 5;

    // Sipariş detayında modele giden en çok ürün satırı
    private const int TicimaxOrderDetailMaxLines = 100;

    /// <summary>Modele giden Ticimax sonuçları: Türkçe harfler kaçışsız, boş alanlar yazılmaz.</summary>
    private static readonly JsonSerializerOptions TicimaxModelJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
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
    /// Satış özetinde ciroya sayılmayıp ayrı toplanan durumlar: onayı ya da ödemesi henüz gelmemiş siparişler (sipariş sayımı da
    /// bunları saymaz).
    /// </summary>
    private static readonly HashSet<WebSiparisDurumlari> TicimaxAwaitingPaymentStatuses =
    [
        WebSiparisDurumlari.OnayBekliyor,
        WebSiparisDurumlari.OdemeBekliyor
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

    private sealed record TicimaxOrderProductSummaryArgs(
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        string? Status = null,
        int MinOrderCount = 1);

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
                + "müşteri, tutar, kaynak ve kargo bilgisi döner; ürün satırları dönmez. Tek siparişin ürünleri için "
                + "ticimax_get_order_by_order_number, birden çok siparişin ürünleri için (ortak ürün, en çok iptal edilen ürün) "
                + "ticimax_get_order_product_summary kullan. \"Kargoya verilmeyi bekleyenler\", \"bu müşterinin siparişleri\" gibi "
                + "sorularda kullan; bir dönemde kaç sipariş olduğu (duruma göre de) soruluyorsa ticimax_get_sales_summary kullan. "
                + "hasMore=true ise sonraki sayfa vardır, toplam bilinmez.",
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
                "Ticimax'ta verilen tarih aralığının satış özeti: sipariş adedi, brüt ciro, iptal / iade hariç net ciro (onayı / ödemesi "
                + "bekleyenler ayrı), ortalama sepet, "
                + "duruma ve sipariş kaynağına göre dağılım, en çok satan 10 ürün. \"Bugün kaç sipariş geldi\", \"bu ay ne kadar sattık\", "
                + "\"en çok satan ürünler\" gibi sorularda kullan. En fazla 1.500 sipariş okunur; isTruncated=true ise toplamlar eksiktir, incompleteReason'daki nedeni kullanıcıya söyle (sipariş sınırıysa aralığı daraltmasını öner).",
                TicimaxCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Başlangıç tarihi (zorunlu, Türkiye saati)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Bitiş tarihi (zorunlu); yalnız gün verilirse o gün dahil." }
                },
                ["startDate", "endDate"]),
            BuildTool(TicimaxGetOrderProductSummaryTool,
                "Ticimax'ta bir dönemin siparişlerindeki ürünleri toplar: her ürün kaç siparişte ve kaç adet geçiyor, hangi siparişlerde. "
                + "\"İptal edilen siparişlerde ortak ürün var mı\", \"en çok iptal / iade edilen ürünler\", \"bu hafta hangi ürünler sipariş "
                + "edildi\" gibi birden çok siparişin ürünlerine bakan sorularda kullan; siparişleri tek tek açma. Ürünler ürün kartında "
                + "toplanır (beden / renk varyasyonları tek satır). sharedProductCount birden çok siparişte geçen ürün sayısıdır; yalnız "
                + "ortak ürünler için minOrderCount=2 ver. En fazla 1.500 sipariş okunur; isTruncated=true ise toplamlar eksiktir, incompleteReason'daki nedeni kullanıcıya söyle (sipariş sınırıysa aralığı daraltmasını öner).",
                TicimaxCredentialHint,
                new()
                {
                    ["startDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi başlangıcı (zorunlu, Türkiye saati)." },
                    ["endDate"] = new() { Type = "string", Format = "date-time", Description = "Sipariş tarihi bitişi (zorunlu); yalnız gün verilirse o gün dahil." },
                    ["status"] = new() { Type = "string", Enum = [.. Enum.GetNames<WebSiparisDurumlari>()], Description = "Yalnız bu durumdaki siparişler (opsiyonel), örn. Iptal; boşsa tümü." },
                    ["minOrderCount"] = new() { Type = "integer", Description = "Yalnız en az bu kadar siparişte geçen ürünler listelenir. Varsayılan 1; ortak ürünler için 2." }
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
                + "gönderir. Bu bir yazma işlemidir ve müşterinin gördüğü sipariş durumunu değiştirir: önce siparişi göster. "
                + ApprovalFlowRule + " İptal ve iade bu araçla yapılamaz.",
                TicimaxCredentialHint,
                new()
                {
                    ["orderId"] = new() { Type = "integer", Description = "Ticimax sipariş ID'si." },
                    ["orderNumber"] = new() { Type = "string", Description = "Sipariş numarası (orderId yoksa)." },
                    ["status"] = new() { Type = "string", Enum = TicimaxAssignableStatusNames, Description = "Yeni durum (zorunlu)." },
                    ["trackingNumber"] = new() { Type = "string", Description = "Kargo takip numarası (opsiyonel, kargoya verildiğinde); verilmezse siparişteki numara korunur." },
                    ["trackingLink"] = new() { Type = "string", Description = "Kargo takip bağlantısı (opsiyonel); verilmezse siparişteki bağlantı korunur." },
                    ["notifyCustomer"] = new() { Type = "boolean", Description = "true ise müşteriye durum e-postası gider. Varsayılan false." },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
                },
                ["status"]),
            BuildTool(TicimaxUpdateStockTool,
                "Ticimax'ta ürün varyasyonlarının stok adedini günceller (tek seferde en fazla 20 varyasyon); güncellemeden sonra stok "
                + "yeniden okunur, isApplied=false olan satırı kullanıcıya bildir. quantity eklenecek miktar değil, yeni toplam stoktur. "
                + "Bu bir yazma işlemidir ve sitedeki satılabilir stoğu değiştirir: önce ticimax_get_stocks ile mevcut stoğu göster. "
                + ApprovalFlowRule + " Ürün kodu birden çok varyasyona uyuyorsa barkod kullan.",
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
                    },
                    [MarketplaceChangeApproval.ChangeIdArgument] = ChangeIdParameter()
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
                () => GetTicimaxSalesSummaryAsync(companyId, args, cancellationToken), r => r.OrderCount, modelData: r => r);
        }

        if (toolName.Equals(TicimaxGetOrderProductSummaryTool, StringComparison.OrdinalIgnoreCase))
        {
            var args = DeserializeOrDefault<TicimaxOrderProductSummaryArgs>(payload) ?? new TicimaxOrderProductSummaryArgs();
            return ExecuteTypedAsync(provider, TicimaxGetOrderProductSummaryTool,
                () => GetTicimaxOrderProductSummaryAsync(companyId, args, cancellationToken), r => r.Products.Count);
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
        var status = ParseTicimaxStatus(args.Status);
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

    // Ürün satırları en çok satanlar için gerekir.
    private async Task<TicimaxSalesSummary> GetTicimaxSalesSummaryAsync(Guid companyId, TicimaxDateRangeArgs args, CancellationToken cancellationToken)
    {
        if (args.StartDate is null || args.EndDate is null)
            throw AppErrors.TicimaxDateRangeRequired;

        var start = ToTicimaxTime(args.StartDate)!.Value;
        var end = ToTicimaxInclusiveEnd(args.EndDate)!.Value;
        var (orders, isTruncated, incompleteReason) = await ReadTicimaxOrdersWithItemsAsync(companyId, start, end, status: null, cancellationToken);

        bool IsRevenue(WebSiparis order) =>
            !Enum.IsDefined(typeof(WebSiparisDurumlari), order.Durum) || !TicimaxNonRevenueStatuses.Contains((WebSiparisDurumlari)order.Durum);

        bool IsAwaitingPayment(WebSiparis order) => TicimaxAwaitingPaymentStatuses.Contains((WebSiparisDurumlari)order.Durum);

        var awaitingOrders = orders.Where(IsAwaitingPayment).ToList();
        var revenueOrders = orders.Where(order => IsRevenue(order) && !IsAwaitingPayment(order)).ToList();
        var lostOrders = orders.Where(order => order.Durum != (int)WebSiparisDurumlari.OnSiparis && !IsRevenue(order)).ToList();
        var netTotal = Round2(revenueOrders.Sum(TicimaxOrderTotal));

        var topProducts = revenueOrders
            .SelectMany(order => (order.Urunler ?? []).Select(line => (order.ID, line)))
            .GroupBy(x => string.IsNullOrWhiteSpace(x.line.StokKodu) ? x.line.UrunAdi ?? string.Empty : x.line.StokKodu.Trim())
            .Select(group => new TicimaxTopProduct(
                group.First().line.UrunAdi,
                NullIfBlank(group.First().line.StokKodu),
                group.Sum(x => x.line.Adet),
                Round2(group.Sum(x => TicimaxUnitPriceWithVat(x.line) * x.line.Adet)),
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
            incompleteReason,
            Round2(orders.Sum(TicimaxOrderTotal)),
            revenueOrders.Count,
            netTotal,
            revenueOrders.Count == 0 ? 0 : Round2(netTotal / revenueOrders.Count),
            lostOrders.Count,
            Round2(lostOrders.Sum(TicimaxOrderTotal)),
            awaitingOrders.Count,
            Round2(awaitingOrders.Sum(TicimaxOrderTotal)),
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
            + "onayı ya da ödemesi bekleyen siparişler de ciroya girmez, awaitingPaymentCount / awaitingPaymentTotal'da ayrıca verilir, "
            + "varsa cevapta ayrıca söyle. En çok satanlar net siparişlerden, satır tutarı KDV dahil hesaplanır.");
    }

    /// <summary>
    /// Dönemin (istenirse tek durumun) siparişlerindeki ürünler, ürün kartı bazında: kaç siparişte, kaç adet, hangi siparişlerde.
    /// Siparişler tek tek açılmadan "iptallerde ortak ürün" gibi soruları cevaplar.
    /// </summary>
    private async Task<TicimaxOrderProductSummary> GetTicimaxOrderProductSummaryAsync(
        Guid companyId, TicimaxOrderProductSummaryArgs args, CancellationToken cancellationToken)
    {
        if (args.StartDate is null || args.EndDate is null)
            throw AppErrors.TicimaxDateRangeRequired;

        var status = ParseTicimaxStatus(args.Status);
        var start = ToTicimaxTime(args.StartDate)!.Value;
        var end = ToTicimaxInclusiveEnd(args.EndDate)!.Value;
        var (orders, isTruncated, incompleteReason) = await ReadTicimaxOrdersWithItemsAsync(companyId, start, end, status, cancellationToken);

        var products = orders
            .SelectMany(order => (order.Urunler ?? []).Select(line => (Order: order, Line: line)))
            .GroupBy(x => TicimaxProductKey(x.Line))
            .Select(group =>
            {
                var groupOrders = group.Select(x => x.Order).DistinctBy(order => order.ID).ToList();
                return new TicimaxOrderProductRow(
                    group.Select(x => NullIfBlank(x.Line.UrunAdi)).FirstOrDefault(name => name is not null),
                    JoinLimited(group.Select(x => NullIfBlank(x.Line.StokKodu)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase),
                        TicimaxProductSummaryMaxStockCodes),
                    groupOrders.Count,
                    group.Sum(x => x.Line.Adet),
                    Round2(group.Sum(x => TicimaxUnitPriceWithVat(x.Line) * x.Line.Adet)),
                    JoinLimited(groupOrders.Select(order => NullIfBlank(order.SiparisNo) ?? order.ID.ToString(CultureInfo.InvariantCulture)),
                        TicimaxProductSummaryMaxOrderNumbers));
            })
            .ToList();

        var minOrderCount = Math.Max(1, args.MinOrderCount);
        var matching = products
            .Where(product => product.OrderCount >= minOrderCount)
            .OrderByDescending(product => product.OrderCount)
            .ThenByDescending(product => product.Quantity)
            .ThenBy(product => product.ProductName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new TicimaxOrderProductSummary(
            start,
            end,
            status is { } code ? TicimaxStatusLabel(code, null) : null,
            orders.Count,
            isTruncated,
            incompleteReason,
            products.Count,
            products.Count(product => product.OrderCount > 1),
            matching.Count,
            matching.Take(TicimaxProductSummaryMaxProducts).ToList(),
            "orderCount okunan sipariş, productCount farklı ürün, sharedProductCount birden çok siparişte geçen ürün sayısıdır. "
            + "Liste minOrderCount'a uyanlardır (matchingProductCount), en çok 100'ü döner. Tutar KDV dahildir; iptal edilen satırlar da sayılır.");
    }

    /// <summary>
    /// Siparişleri ürün satırlarıyla sayfa sayfa okur. Okuma sürerken gelen yeni sipariş sayfaları kaydırır; iki sayfada görünen
    /// sipariş bir kez sayılır. Üst sınıra (<see cref="TicimaxSummaryMaxPages"/> sayfa) varılırsa ya da ilk sayfadan sonra bir
    /// sayfa okunamazsa okunanlarla IsTruncated döner, IncompleteReason nedenini yazar; ilk sayfa okunamazsa hata fırlatılır.
    /// </summary>
    private async Task<TicimaxSummaryOrders> ReadTicimaxOrdersWithItemsAsync(
        Guid companyId, DateTime start, DateTime end, int? status, CancellationToken cancellationToken)
    {
        var orders = new List<WebSiparis>();
        var orderIds = new HashSet<int>();

        for (var page = 1; ; page++)
        {
            List<WebSiparis> batch;
            try
            {
                batch = await SearchTicimaxSummaryPageAsync(companyId,
                    new TicimaxOrderSearchQuery(start, end, status, IncludeItems: true, Page: page, PageSize: TicimaxSummaryPageSize), cancellationToken);
            }
            catch (AppException ex) when (page > 1)
            {
                // Okunan sayfalar atılmaz; model toplamın eksik olduğunu ve nedenini görür.
                return new(orders, true, $"{orders.Count} sipariş okundu, {page}. sayfa okunamadı ({ex.Message}). Toplamlar eksiktir.");
            }

            orders.AddRange(batch.Where(order => orderIds.Add(order.ID)));

            if (batch.Count < TicimaxSummaryPageSize)
                return new(orders, false, null);
            if (page == TicimaxSummaryMaxPages)
                return new(orders, true, $"En çok {TicimaxSummaryPageSize * TicimaxSummaryMaxPages} sipariş okunur, dönemde daha fazlası var. Toplamlar eksiktir.");
        }
    }

    /// <summary>Özetin bir sayfası; istek sınırına (429) takılırsa bekleyip yeniden ister, hepsi dolarsa hatayı fırlatır.</summary>
    private async Task<List<WebSiparis>> SearchTicimaxSummaryPageAsync(Guid companyId, TicimaxOrderSearchQuery query, CancellationToken cancellationToken)
    {
        foreach (var delay in TicimaxSummaryRetryDelays)
        {
            try
            {
                return await _ticimaxService.SearchOrdersAsync(companyId, query, cancellationToken);
            }
            catch (AppException ex) when (ex.ErrorCode == AppErrors.TicimaxTooManyRequests.ErrorCode)
            {
                await Task.Delay(delay, cancellationToken);
            }
        }

        return await _ticimaxService.SearchOrdersAsync(companyId, query, cancellationToken);
    }

    /// <summary>
    /// Tek siparişi okur; servis hatası (yetki, istek sınırı, bağlantı) "sipariş yok" sayılmaz, araç hatası olarak döner.
    /// </summary>
    private static async Task<MarketplaceToolResult> ReadTicimaxOrderAsync(string toolName, Func<Task<WebSiparis?>> read)
    {
        try
        {
            return ToTicimaxOrderResult(toolName, await read());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return MarketplaceToolResult.Fail("ticimax", toolName, ex.Message);
        }
    }

    /// <summary>
    /// Ticimax siparişinin sohbet sonucu: ekrandaki sipariş kartı ham kayıttan (<c>DataJson</c>) çizilir, modele ürün satırlarıyla
    /// kısa özet gider. Ham kayıt 100'ü aşkın alanla geldiğinden genel önizleme ürün satırlarına ulaşmadan keser.
    /// </summary>
    private static MarketplaceToolResult ToTicimaxOrderResult(string toolName, WebSiparis? order)
    {
        var result = MarketplaceToolResult.Ok("ticimax", toolName, JsonSerializer.Serialize(order), order is null ? 0 : 1);
        if (order is null)
            return result;

        return result with
        {
            ModelResultJson = JsonSerializer.Serialize(
                new { success = true, toolName, rowCount = 1, result = ToTicimaxOrderDetail(order) },
                TicimaxModelJsonOptions)
        };
    }

    private static TicimaxOrderDetail ToTicimaxOrderDetail(WebSiparis order)
    {
        var lines = order.Urunler ?? [];

        return new TicimaxOrderDetail(
            order.ID,
            NullIfBlank(order.SiparisNo),
            order.SiparisTarihi,
            TicimaxStatusName(order.Durum),
            TicimaxStatusLabel(order.Durum, order.SiparisDurumu),
            order.DurumGuncellemeTarihi is { } changed ? ToNullableTicimaxDate(changed) : null,
            NullIfBlank(order.AdiSoyadi),
            order.UyeID > 0 ? order.UyeID : null,
            NullIfBlank(order.Mail),
            NullIfBlank(order.TeslimatAdresi?.AliciTelefon),
            FormatTicimaxAddress(order.TeslimatAdresi),
            TicimaxOrderTotal(order),
            NullIfBlank(order.ParaBirimi),
            Round2(order.KargoTutari),
            Round2(order.IndirimTutari),
            NullIfBlank(order.SiparisKaynagi),
            order.IsMarketplace,
            NullIfBlank(order.PaketlemeDurumu),
            NullIfBlank(order.KargoFirmaTanim),
            NullIfBlank(order.KargoTakipNo),
            NullIfBlank(order.KargoTakipLink),
            NullIfBlank(order.FaturaNo),
            NullIfBlank(order.SiparisNotu),
            lines.Count,
            lines.Take(TicimaxOrderDetailMaxLines).Select(line => new TicimaxOrderDetailLine(
                NullIfBlank(line.UrunAdi),
                NullIfBlank(line.StokKodu),
                NullIfBlank(line.Barkod),
                line.Adet,
                Round2(TicimaxUnitPriceWithVat(line)),
                NullIfBlank(line.DurumAd),
                NullIfBlank(line.IadeNeden))).ToList());
    }

    private static string? FormatTicimaxAddress(TeslimatAdres? address)
    {
        if (address is null)
            return null;

        var parts = new[] { address.Adres, address.Ilce, address.Il }.Select(NullIfBlank).OfType<string>().ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    // Ürün kartı bazında toplanır; kart kimliği gelmezse stok kodu, o da yoksa ürün adı.
    private static string TicimaxProductKey(WebSiparisUrun line) =>
        line.UrunKartiID > 0 ? $"card:{line.UrunKartiID}"
        : !string.IsNullOrWhiteSpace(line.StokKodu) ? $"code:{line.StokKodu.Trim().ToUpperInvariant()}"
        : $"name:{line.UrunAdi?.Trim().ToUpperInvariant()}";

    /// <summary>İlk <paramref name="max"/> değeri virgülle birleştirir, kalanların sayısını ekler; değer yoksa <c>null</c>.</summary>
    private static string? JoinLimited(IEnumerable<string> values, int max)
    {
        var list = values.ToList();
        if (list.Count == 0)
            return null;

        var joined = string.Join(", ", list.Take(max));
        return list.Count > max ? $"{joined} (+{list.Count - max})" : joined;
    }

    private static int? ParseTicimaxStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return null;

        if (!Enum.TryParse<WebSiparisDurumlari>(status.Trim(), ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            throw AppErrors.TicimaxInvalidOrderStatus(status);

        return (int)parsed;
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
                TicimaxOrderStatusNames.All.GetValueOrDefault(log.Durum, log.Durum.ToString()))).ToList());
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
        // Servis hatası yutulmaz: kesinti "sipariş bulunamadı" sanılmasın.
        WebSiparis? order;
        if (orderId is > 0)
            order = await _ticimaxService.GetOrderByOrderIdOrThrowAsync(companyId, orderId.Value, cancellationToken);
        else if (!string.IsNullOrWhiteSpace(orderNumber))
            order = await _ticimaxService.GetOrderByOrderNumberOrThrowAsync(companyId, orderNumber, cancellationToken);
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
        Round2(TicimaxUnitPriceWithVat(line)));

    // Ticimax satır tutarı KDV hariç birim fiyattır.
    private static double TicimaxUnitPriceWithVat(WebSiparisUrun line) => line.Tutar * (1 + line.KdvOrani / 100d);

    private static string? TicimaxStatusName(int status) =>
        Enum.IsDefined(typeof(WebSiparisDurumlari), status) ? ((WebSiparisDurumlari)status).ToString() : null;

    private static string? TicimaxStatusLabel(int status, string? fallback) =>
        Enum.IsDefined(typeof(WebSiparisDurumlari), status) && TicimaxOrderStatusNames.All.TryGetValue((WebSiparisDurumlari)status, out var label)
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

    /// <summary>Özetin okuduğu siparişler; IncompleteReason doluysa toplam eksiktir (sayfa sınırı ya da okunamayan sayfa).</summary>
    private sealed record TicimaxSummaryOrders(List<WebSiparis> Orders, bool IsTruncated, string? IncompleteReason);

    private sealed record TicimaxSalesSummary(
        DateTime StartDate,
        DateTime EndDate,
        int OrderCount,
        bool IsTruncated,
        string? IncompleteReason,
        double GrossTotal,
        int NetOrderCount,
        double NetTotal,
        double AverageBasket,
        int CancelledOrReturnedCount,
        double CancelledOrReturnedTotal,
        int AwaitingPaymentCount,
        double AwaitingPaymentTotal,
        List<string> Currencies,
        List<TicimaxSummaryGroup> ByStatus,
        List<TicimaxSummaryGroup> BySource,
        List<TicimaxTopProduct> TopProducts,
        string Note);

    private sealed record TicimaxSummaryGroup(string Name, int Count, double Total);

    private sealed record TicimaxOrderProductSummary(
        DateTime StartDate,
        DateTime EndDate,
        string? Status,
        int OrderCount,
        bool IsTruncated,
        string? IncompleteReason,
        int ProductCount,
        int SharedProductCount,
        int MatchingProductCount,
        List<TicimaxOrderProductRow> Products,
        string Note);

    private sealed record TicimaxOrderProductRow(
        string? ProductName,
        string? StockCodes,
        int OrderCount,
        double Quantity,
        double Total,
        string? OrderNumbers);

    private sealed record TicimaxOrderDetail(
        int OrderId,
        string? OrderNumber,
        DateTime OrderDate,
        string? Status,
        string? StatusLabel,
        DateTime? StatusChangedDate,
        string? CustomerName,
        int? CustomerId,
        string? CustomerEmail,
        string? CustomerPhone,
        string? DeliveryAddress,
        double Total,
        string? Currency,
        double ShippingFee,
        double Discount,
        string? Source,
        bool IsMarketplace,
        string? PackagingStatus,
        string? CargoCompany,
        string? TrackingNumber,
        string? TrackingLink,
        string? InvoiceNumber,
        string? Note,
        int ItemCount,
        List<TicimaxOrderDetailLine> Items);

    private sealed record TicimaxOrderDetailLine(
        string? ProductName,
        string? StockCode,
        string? Barcode,
        double Quantity,
        double UnitPrice,
        string? LineStatus,
        string? ReturnReason);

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
