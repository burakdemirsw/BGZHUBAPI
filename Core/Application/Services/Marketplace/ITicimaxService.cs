using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using TicimaxOrderService;

namespace Application.Services.Marketplace;

/// <summary>
/// Ticimax okuma (select) operasyonları.
/// </summary>
public interface ITicimaxService
{
    Task<WebSiparis?> GetOrderByOrderIdAsync(Guid companyId, int orderId, CancellationToken cancellationToken = default);

    Task<WebSiparis?> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün kartlarını varyasyonları (stok, fiyat) ile birlikte getirir.
    /// </summary>
    Task<List<TicimaxProductResponse>> GetProductsAsync(Guid companyId, TicimaxProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya ürün koduna göre ürünün varyasyon bazlı stok bilgisini getirir.
    /// </summary>
    Task<List<TicimaxProductStockResponse>> GetStocksAsync(Guid companyId, TicimaxStockQuery query, CancellationToken cancellationToken = default);
}
