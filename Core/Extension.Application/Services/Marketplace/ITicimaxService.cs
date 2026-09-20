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
    /// Siparişleri tarih aralığı ve sayfalama ile (ürün ve ödeme detaylarıyla) listeler; en yeni sipariş önce gelir.
    /// </summary>
    Task<List<WebSiparis>> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün kartlarını varyasyonları (stok, fiyat) ile birlikte getirir.
    /// </summary>
    Task<List<TicimaxProductResponse>> GetProductsAsync(Guid companyId, TicimaxProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya ürün koduna göre ürünün varyasyon bazlı stok bilgisini getirir.
    /// </summary>
    Task<List<TicimaxProductStockResponse>> GetStocksAsync(Guid companyId, TicimaxStockQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Üyeleri (müşterileri) ID, e-posta, telefon veya müşteri kodu ile listeler; istenirse adresleri de yükler.
    /// </summary>
    Task<List<TicimaxCustomerResponse>> GetCustomersAsync(Guid companyId, TicimaxCustomerQuery query, CancellationToken cancellationToken = default);
}
