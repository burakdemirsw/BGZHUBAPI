using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Boyner sipariş, ürün ve stok operasyonları.
/// </summary>
public interface IBoynerService
{
    /// <summary>
    /// Boyner siparişlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<BoynerOrderResponse?> GetOrdersAsync(Guid companyId, BoynerOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Boyner ürünlerini (stok ve fiyat bilgisiyle) filtre parametreleriyle listeler.
    /// </summary>
    Task<BoynerProductResponse?> GetProductsAsync(Guid companyId, BoynerProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod, ürün kodu veya tarih aralığı ile ürün bilgilerini (tüm varyantlar, tüm sayfalar) çeker.
    /// </summary>
    Task<BoynerProductInfoResponse> GetProductInfoAsync(Guid companyId, BoynerProductInfoQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya ürün kodu ile ürünün (tüm varyantlarıyla) stok ve fiyat bilgisini çeker.
    /// </summary>
    Task<BoynerProductStockResponse> GetProductStockAsync(Guid companyId, BoynerProductStockQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod bazlı stok/fiyat güncellemesini Boyner'e gönderir; sonuç batchRequestId ile asenkron sorgulanır.
    /// </summary>
    Task<BoynerBatchRequestResponse?> UpdatePriceAndInventoryAsync(Guid companyId, BoynerPriceAndInventoryRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stok/fiyat güncellemesinin batch sonucunu çeker.
    /// </summary>
    Task<BoynerBatchRequestResultResponse?> GetBatchRequestResultAsync(Guid companyId, string batchRequestId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tarih aralığındaki siparişleri tarayıp müşteri ID, e-posta, ad veya telefon ile eşleşen müşteri profillerini türetir.
    /// </summary>
    Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, BoynerCustomerQuery query, CancellationToken cancellationToken = default);
}
