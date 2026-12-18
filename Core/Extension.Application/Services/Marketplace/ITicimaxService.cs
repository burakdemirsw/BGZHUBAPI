using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using TicimaxOrderService;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Ticimax okuma (select) operasyonları.
/// </summary>
public interface ITicimaxService
{
    /// <summary>
    /// Ticimax sipariş ID'si ile tekil siparişi (ürün ve ödeme detaylarıyla) getirir.
    /// </summary>
    Task<WebSiparis?> GetOrderByOrderIdAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş numarası ile tekil siparişi (ürün ve ödeme detaylarıyla) getirir.
    /// </summary>
    Task<WebSiparis?> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş numarası ile tekil siparişi (ürün ve ödeme detaylarıyla) getirir; sitede yoksa null. <see cref="GetOrderByOrderNumberAsync"/>'ten
    /// farklı olarak servis hatası yutulmaz (<c>TICIMAX_API</c>, istek sınırında <c>TICIMAX_023</c>); istek sınırına takılınca kısa bekleyip
    /// yeniden dener. Müşteriye "sipariş bulunamadı" diyen ekranlar (sipariş takip, iade) bunu kullanır: kesinti "sipariş yok" sanılmamalı.
    /// </summary>
    Task<WebSiparis?> GetOrderByOrderNumberOrThrowAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// <see cref="GetOrderByOrderNumberOrThrowAsync"/> ile aynı, sipariş ID'siyle: ürün ve ödeme detaylarıyla getirir, sitede yoksa null,
    /// servis hatası yutulmaz. AI Sohbet'in sipariş araçları bunu kullanır.
    /// </summary>
    Task<WebSiparis?> GetOrderByOrderIdOrThrowAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tek siparişi ID ya da numarasıyla (ürün / ödeme detayı olmadan) okur; sitede yoksa null. <see cref="GetOrderByOrderIdAsync"/>
    /// ve <see cref="GetOrderByOrderNumberAsync"/>'ten farklı olarak servis hatası yutulmaz (<c>TICIMAX_API</c> fırlatılır):
    /// "sipariş yok" ile "servis hatası" ayırt edilebilmeli.
    /// </summary>
    Task<WebSiparis?> FindOrderAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişleri tarih aralığı ve sayfalama ile (ürün ve ödeme detaylarıyla) listeler; en yeni sipariş önce gelir.
    /// </summary>
    Task<List<WebSiparis>> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// <see cref="GetOrdersAsync"/> ile aynı liste; servis hatası yutulmaz (<c>TICIMAX_API</c> fırlatılır). Siparişleri aktaran /
    /// izleyen okumalar bunu kullanır: kesinti "sipariş yok" sanılmamalı.
    /// </summary>
    Task<List<WebSiparis>> GetOrdersOrThrowAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Durumu verilen aralıkta değişen siparişleri (ürün / ödeme detayı olmadan) sayfalı listeler. <see cref="GetOrdersAsync"/>'ten
    /// farklı olarak servis hatası yutulmaz (<c>TICIMAX_API</c> fırlatılır): "sipariş yok" ile "servis hatası" ayırt edilebilmeli.
    /// </summary>
    Task<List<WebSiparis>> GetOrdersByStatusDateAsync(Guid companyId, TicimaxOrderStatusDateQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tarih aralığındaki (Türkiye saati) geçerli siparişleri sayar: ön sipariş, ödemesi / onayı bekleyen, iptal edilmiş
    /// ve silinmiş siparişler sayılmaz. Ticimax toplam sayı vermediği için siparişler sayfa sayfa okunur; aralıkta
    /// <paramref name="maxOrders"/>'dan çok sipariş varsa null döner. Servis hatası fırlatılır.
    /// </summary>
    Task<int?> CountOrdersAsync(Guid companyId, DateTime startDate, DateTime endDate, int maxOrders, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün kartlarını varyasyonları (stok, fiyat) ile birlikte getirir.
    /// </summary>
    Task<List<TicimaxProductResponse>> GetProductsAsync(Guid companyId, TicimaxProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün (varyasyon stok) koduna göre ürün kartlarını tüm varyasyonlarıyla getirir.
    /// </summary>
    Task<List<TicimaxProductResponse>> GetProductsByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkoda göre ürün kartını tüm varyasyonlarıyla getirir.
    /// </summary>
    Task<List<TicimaxProductResponse>> GetProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Düzenlenme, eklenme veya stok güncelleme tarihine göre ürün kartlarını sayfalı getirir.
    /// </summary>
    Task<List<TicimaxProductResponse>> GetProductsByDateRangeAsync(Guid companyId, TicimaxProductDateRangeQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya ürün koduna göre ürünün varyasyon bazlı stok bilgisini getirir.
    /// </summary>
    Task<List<TicimaxProductStockResponse>> GetStocksAsync(Guid companyId, TicimaxStockQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Üyeleri (müşterileri) ID, e-posta, telefon veya müşteri kodu ile listeler; istenirse adresleri de yükler.
    /// </summary>
    Task<List<TicimaxCustomerResponse>> GetCustomersAsync(Guid companyId, TicimaxCustomerQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişleri tarih, durum ve üyeye göre sayfalı arar; en yeni sipariş önce gelir. Servis hatası fırlatılır
    /// (<c>TICIMAX_API</c>): "sipariş yok" ile "servis hatası" ayırt edilebilmeli.
    /// </summary>
    Task<List<WebSiparis>> SearchOrdersAsync(Guid companyId, TicimaxOrderSearchQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişin durum değişiklikleri (hangi durum, ne zaman).
    /// </summary>
    Task<List<WebSiparisDurumLog>> GetOrderStatusHistoryAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade / iptal nedeniyle karta yapılan geri ödemeler.
    /// </summary>
    Task<List<IadeOdeme>> GetRefundPaymentsAsync(Guid companyId, TicimaxRefundPaymentQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ödeme adımında hata alan (tamamlanamayan) ödemeler, en yenisi önce.
    /// </summary>
    Task<List<BLHataliOdeme>> GetFailedPaymentsAsync(Guid companyId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün kartına yazılan müşteri yorumları.
    /// </summary>
    Task<List<TicimaxProductService.UrunYorum>> GetProductReviewsAsync(Guid companyId, int productCardId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün kartının geçtiği aktif kombin kayıtları: ürün kombinin sahibi (KombinUrunKartiId) ya da parçası (UrunKartiId)
    /// olabilir. Servis hatası yutulmaz (<c>TICIMAX_API</c> fırlatılır); kombini yoksa boş liste.
    /// </summary>
    Task<List<TicimaxProductService.KombinUrun>> GetProductCombinationsAsync(Guid companyId, int productCardId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hediye çekini koduyla getirir (indirim, geçerlilik, kalan kullanım); bulunamazsa null.
    /// </summary>
    Task<WebHediyeCekiResponse?> GetGiftVoucherAsync(Guid companyId, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişin durumunu değiştirir; istenirse kargo takip bilgisini yazar ve müşteriye e-posta gönderir.
    /// </summary>
    Task<TicimaxOrderStatusUpdateResult> UpdateOrderStatusAsync(Guid companyId, TicimaxUpdateOrderStatusRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade talebi akışının durum yazması: siparişi iade durumlarından birine ya da bir hazırlık / teslimat durumuna alır;
    /// iptal ve silme yazılamaz. Stok hareketi yapılmaz, Ticimax müşteriye e-posta göndermez, siparişin kargo takip bilgisi
    /// korunur.
    /// </summary>
    /// <param name="order">Siteden okunmuş sipariş.</param>
    Task<TicimaxOrderStatusUpdateResult> SetReturnStatusAsync(Guid companyId, WebSiparis order, WebSiparisDurumlari status, CancellationToken cancellationToken = default);

    /// <summary>
    /// Varyasyonların stok adedini barkod / ürün koduyla bulup günceller; sonra Ticimax'tan yeniden okuyup sonucu döner.
    /// </summary>
    Task<List<TicimaxStockUpdateResult>> UpdateStocksAsync(Guid companyId, TicimaxUpdateStockRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// İade yerine değişimde müşterinin seçtiği ürünler için sipariş açar (SaveSiparis). Site siparişi reddederse sitenin
    /// mesajıyla istisna fırlatılır.
    /// </summary>
    Task<TicimaxSavedOrder> CreateExchangeOrderAsync(Guid companyId, WebSiparisSaveRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hediye çeki açar (HediyeCekiOlustur) ve sitedeki kodunu döner. Sitenin çeki nasıl kaydettiği
    /// <see cref="GetGiftVoucherAsync"/> ile ayrıca okunmalıdır; uygulamalar doğrudan bunu değil
    /// <see cref="ITicimaxGiftVoucherIssuer"/>'ı kullanır.
    /// </summary>
    Task<string> CreateGiftVoucherAsync(Guid companyId, WebHediyeCekiOlusturRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sitede tanımlı bütün kategoriler. Servis hatası yutulmaz (<c>TICIMAX_API</c> fırlatılır).
    /// </summary>
    Task<List<TicimaxCategory>> GetCategoriesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sitede tanımlı bütün markalar. Servis hatası yutulmaz (<c>TICIMAX_API</c> fırlatılır).
    /// </summary>
    Task<List<TicimaxBrand>> GetBrandsAsync(Guid companyId, CancellationToken cancellationToken = default);
}
