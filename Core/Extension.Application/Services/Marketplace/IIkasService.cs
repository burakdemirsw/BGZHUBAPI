using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// İkas okuma (select) operasyonları.
/// </summary>
public interface IIkasService
{
    /// <summary>
    /// Order number bazlı tek siparişi getirir.
    /// </summary>
    Task<List<IkasOrder>> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişleri tarih aralığı, müşteri e-postası ve paket/ödeme durumu filtreleriyle sayfalı listeler.
    /// </summary>
    Task<IkasOrderPage> GetOrdersAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünleri serbest metin, SKU, barkod veya ürün ID ile arar; varyant fiyat ve depo stoklarıyla döner.
    /// </summary>
    Task<List<IkasProductDetailResponse>> GetProductsAsync(Guid companyId, IkasProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün kodu (varyant SKU) listesine uyan ürünleri tüm varyantlarıyla getirir.
    /// </summary>
    Task<List<IkasProductDetailResponse>> GetProductsBySkusAsync(Guid companyId, IReadOnlyCollection<string> skus, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod listesine uyan ürünleri tüm varyantlarıyla getirir.
    /// </summary>
    Task<List<IkasProductDetailResponse>> GetProductsByBarcodesAsync(Guid companyId, IReadOnlyCollection<string> barcodes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Son güncellenme tarihi (updatedAt) aralığındaki ürünleri sayfalı getirir.
    /// </summary>
    Task<IkasProductPage> GetProductsByDateRangeAsync(Guid companyId, IkasProductsByDateQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod/ürün kodu ile varyant stoklarını getirir. Kod verilmeyip MaxStockCount verilirse kritik stok taraması yapar.
    /// </summary>
    Task<List<IkasVariantStockResponse>> GetStocksAsync(Guid companyId, IkasStockQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mağazanın stok lokasyonlarını (depo/mağaza) getirir.
    /// </summary>
    Task<List<IkasStockLocationResponse>> GetStockLocationsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mağazanın sipariş etiketleri (silinmişler hariç); kısa süre önbellekte tutulur.
    /// </summary>
    Task<List<IkasOrderTagResponse>> GetOrderTagsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Varyant/depo stok sayılarını mutlak değer olarak günceller.
    /// </summary>
    Task<bool> UpdateStocksAsync(Guid companyId, UpdateIkasStockRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Varyant fiyatlarını günceller.
    /// </summary>
    Task<bool> UpdateVariantPricesAsync(Guid companyId, UpdateIkasVariantPricesRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod / ürün koduyla bulunan varyantların depo stoğunu yeni toplam adede çeker; eski ve yeni adedi döner.
    /// </summary>
    Task<List<IkasStockChangeResult>> ChangeVariantStocksAsync(Guid companyId, IkasStockChangeRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod / ürün koduyla bulunan varyantların fiyatını değiştirir. Verilmeyen fiyat alanları (indirimli fiyat, alış
    /// fiyatı, para birimi) olduğu gibi korunur.
    /// </summary>
    Task<List<IkasPriceChangeResult>> ChangeVariantPricesAsync(Guid companyId, IkasPriceChangeRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişin henüz gönderilmemiş bütün ürünlerini kargoya verildi olarak işaretler (fulfillOrder).
    /// </summary>
    Task<IkasShipmentResult> FulfillOrderAsync(Guid companyId, IkasFulfillOrderRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Var olan sipariş paketinin durumunu / kargo takip bilgisini değiştirir (updateOrderPackageStatus).
    /// </summary>
    Task<IkasShipmentResult> UpdatePackageStatusAsync(Guid companyId, IkasUpdatePackageStatusRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Müşterileri ID, e-posta, telefon veya serbest metin ile arar; adresleriyle birlikte sayfalı döner.
    /// </summary>
    Task<IkasCustomerPage> GetCustomersAsync(Guid companyId, IkasCustomerQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünleri web sitesindeki hâliyle (görünürlük, sitenin fiyat listesi ve depoları, ürün adresi, görsel adresleri)
    /// sayfalı getirir; sıra eklenme tarihidir. Açıklama dönmez. Okunamazsa boş liste yerine hata fırlatır.
    /// </summary>
    Task<IkasSiteProductPage> GetSiteProductsAsync(Guid companyId, int page, int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// <see cref="GetSiteProductsAsync"/> gibi, ama en son eklenen ürün önce (yalnız ilk sayfa; öneri listeleri için).
    /// </summary>
    Task<IkasSiteProductPage> GetNewestSiteProductsAsync(Guid companyId, int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tek ürünü web sitesindeki hâliyle, açıklamasıyla birlikte getirir; bulunamazsa null.
    /// </summary>
    Task<IkasSiteProduct?> GetSiteProductAsync(Guid companyId, string productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş açmak için gereken mağaza bilgileri: sipariş yazma izni, satış kanalları ve tanımlı ödeme yöntemleri. Siparişlere
    /// bakılmaz.
    /// </summary>
    Task<IkasOrderSetup> GetOrderSetupAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Mağazanın silinmemiş satış kanalları; siparişlere bakılmaz.</summary>
    Task<IReadOnlyList<IkasSalesChannel>> GetSalesChannelsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Türkiye'deki il ve ilçenin ikas kayıtları; il ya da ilçe bulunamazsa o kısım null döner.</summary>
    Task<IkasAddressRegion?> FindAddressRegionAsync(Guid companyId, string cityName, string districtName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş açar. ikas isteği reddettiyse <see cref="IkasRequestRejectedException"/>; başka bir hatada siparişin açılıp
    /// açılmadığı bilinmez, yeniden gönderilmez. İstek gövdesi (kişisel veri) istek loguna yazılmaz.
    /// </summary>
    Task<IkasCreatedOrder> CreateOrderAsync(Guid companyId, IkasCreateOrderRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sipariş satırlarını iptal eder ve stoklarını geri ekler (<c>cancelOrderLine</c>); ödenmiş tutar iade edilmez. ikas isteği
    /// reddettiyse <see cref="IkasRequestRejectedException"/>; başka bir hatada iptalin yapılıp yapılmadığı bilinmez, sipariş yeniden
    /// okunmalıdır.
    /// </summary>
    Task CancelOrderLinesAsync(Guid companyId, string orderId, IReadOnlyList<IkasCancelOrderLine> lines, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ham GraphQL sorgusunu İkas Admin API'sinde çalıştırır ve yanıtın <c>data</c> bölümünü olduğu gibi döner.
    /// Mutation yalnızca <see cref="GraphQlQueryRequest.AllowMutation"/> true ise çalışır.
    /// </summary>
    Task<JsonElement?> ExecuteGraphQlAsync(Guid companyId, GraphQlQueryRequest request, CancellationToken cancellationToken = default);

    /// <summary>Mağazada bu uygulamanın (bağlantının client_id'si) kayıtlı bildirim adresleri; silinmişler gelmez.</summary>
    Task<List<IkasWebhook>> ListWebhooksAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kapsamların bildirim adresini kaydeder (saveWebhook, Admin API v1); kapsamda başka adres kayıtlıysa onun yerine geçer. ikas
    /// kaydı reddederse hata fırlatır. Adres herkese açık bir <c>https</c> adresi olmalıdır.
    /// </summary>
    Task<List<IkasWebhook>> SaveWebhookAsync(Guid companyId, IReadOnlyCollection<string> scopes, string endpoint, CancellationToken cancellationToken = default);
}
