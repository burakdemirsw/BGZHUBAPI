using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Trendyol sipariş, ürün, müşteri sorusu ve iade operasyonları.
/// Doğrulama veya Trendyol API hatasında InvalidOperationException fırlatır.
/// </summary>
public interface ITrendyolService
{
    /// <summary>
    /// Trendyol sipariş paketlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<TrendyolOrderResponse?> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol sipariş paketlerini tarih aralığına göre çeker.
    /// </summary>
    Task<TrendyolOrderResponse?> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş tarihi verilen aralıkta olan paketleri listeler (en yeni sipariş önce). Trendyol'un tarih filtresi paketin
    /// son hareketine baktığından paketler taranıp süzülür ve sayfalama burada yapılır; adetler sipariş özetiyle aynıdır.
    /// "Cancelled" durumu tedarik edilemeyenleri de kapsar.
    /// </summary>
    Task<TrendyolOrderResponse> GetOrdersByOrderDateAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş tarihi verilen aralıkta olan siparişleri sayar: tekil sipariş, iptal, paket adedi ve durum dağılımı.
    /// Listenin tarih filtresi paketin son hareketine baktığından adet oradan okunmaz, paketler taranıp süzülür.
    /// </summary>
    Task<TrendyolOrderSummary> GetOrderSummaryAsync(Guid companyId, TrendyolOrderSummaryQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da sipariş numarasına göre sipariş paketlerini çeker.
    /// </summary>
    Task<TrendyolOrderResponse?> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da paket numarasına (shipmentPackageId) göre sipariş paketini çeker.
    /// </summary>
    Task<TrendyolOrderResponse?> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol onaylı ürünlerin stok ve fiyat bilgilerini listeler; filtre verilmezse tüm onaylı ürünleri sayfalı döner.
    /// </summary>
    Task<TrendyolProductInventoryResponse?> GetProductsInventoryAndPriceAsync(Guid companyId, TrendyolProductInventoryQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol onaylı ürünlerini içerik bilgisiyle (başlık, marka, kategori, görsel, özellikler, varyantlar) listeler.
    /// Filtre verilmezse tüm onaylı ürünleri sayfalı döner.
    /// </summary>
    Task<TrendyolApprovedProductResponse?> GetApprovedProductsAsync(Guid companyId, TrendyolApprovedProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün (model) koduna — Trendyol productMainId — göre onaylı ürünün tüm renk ve varyantlarını çeker.
    /// </summary>
    Task<TrendyolApprovedProductResponse?> GetApprovedProductsByProductCodeAsync(Guid companyId, string productCode, int page = 0, int size = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkoda göre onaylı ürünü (barkodun bağlı olduğu content ve varyantlarıyla) çeker.
    /// </summary>
    Task<TrendyolApprovedProductResponse?> GetApprovedProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tarih aralığında açılan veya değişen onaylı ürünleri çeker; dateQueryType verilmezse Trendyol varsayılanı uygulanır.
    /// </summary>
    Task<TrendyolApprovedProductResponse?> GetApprovedProductsByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, string? dateQueryType = null, int page = 0, int size = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da barkod bazlı stok ve fiyat günceller (yazma işlemi). Asenkron çalışır; batchRequestId döner.
    /// </summary>
    Task<TrendyolBatchRequestResponse?> UpdatePriceAndInventoryAsync(Guid companyId, TrendyolUpdatePriceAndInventoryRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol toplu işleminin (ör. stok/fiyat güncelleme) kalem bazlı sonucunu çeker.
    /// </summary>
    Task<TrendyolBatchRequestResult?> GetBatchRequestResultAsync(Guid companyId, string batchRequestId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da barkoda göre ürün temel bilgisini (onay/arşiv durumu, contentId) çeker.
    /// </summary>
    Task<TrendyolProductBaseResponse?> GetProductBaseByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tarih aralığındaki siparişleri tarayıp müşteri ID, e-posta, ad veya telefon ile eşleşen müşteri profillerini türetir.
    /// </summary>
    Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, TrendyolCustomerQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol müşteri sorularını durum, barkod ve tarih aralığına göre listeler.
    /// </summary>
    Task<TrendyolQuestionResponse?> GetCustomerQuestionsAsync(Guid companyId, TrendyolQuestionQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da cevap bekleyen bir müşteri sorusunu cevaplar (yazma işlemi; cevap müşteriye yayınlanır).
    /// </summary>
    Task<TrendyolAnswerQuestionResponse?> AnswerCustomerQuestionAsync(Guid companyId, TrendyolAnswerQuestionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol iade taleplerini (claim) durum, sipariş numarası ve tarih aralığına göre listeler.
    /// </summary>
    Task<TrendyolClaimResponse?> GetClaimsAsync(Guid companyId, TrendyolClaimQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da WaitingInAction durumundaki iade kalemlerini onaylar (yazma işlemi). Trendyol gövdesiz HTTP 200 döner.
    /// </summary>
    Task ApproveClaimItemsAsync(Guid companyId, TrendyolApproveClaimItemsRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Fatura linkinin gönderilmesine engel durumu bulur, hiçbir şey göndermez: eksik / geçersiz alan, daha önce faturası gönderilmiş
    /// paket, numarası ya da tarihi eksik mikro ihracat paketi. Son bir ayda bulunamayan paket engel sayılmaz (Trendyol daha eskisini
    /// okutmaz, kararı gönderimde Trendyol verir). Engel yoksa null; Trendyol hatasında fırlatır.
    /// </summary>
    Task<string?> FindInvoiceLinkErrorAsync(Guid companyId, TrendyolSendInvoiceLinkRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Paketin fatura linkini Trendyol'a gönderir (yazma işlemi; Trendyol faturayı müşteriye iletir, paket başına tek fatura kabul
    /// eder). Göndermeden önce <see cref="FindInvoiceLinkErrorAsync"/> denetimini yineler. Trendyol gövdesiz HTTP 201 döner.
    /// </summary>
    Task SendInvoiceLinkAsync(Guid companyId, TrendyolSendInvoiceLinkRequest request, CancellationToken cancellationToken = default);
}
