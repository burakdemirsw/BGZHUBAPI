using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Shopify okuma (select) operasyonları.
/// </summary>
public interface IShopifyService
{
    /// <summary>
    /// Shopify siparişini orderId parametresi ile çeker.
    /// </summary>
    Task<ShopifyOrder?> GetOrdersAsync(Guid companyId, ShopifyOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Shopify siparişlerini tarih/durum filtresi ve cursor sayfalama ile listeler.
    /// </summary>
    Task<ShopifyOrderPage?> GetOrderListAsync(Guid companyId, ShopifyOrderListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Shopify ürünlerini arama filtresi ve cursor sayfalama ile listeler.
    /// </summary>
    Task<ShopifyProductPage?> GetProductsAsync(Guid companyId, ShopifyProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya ürün koduna göre varyantların lokasyon bazlı stok bilgisini çeker.
    /// </summary>
    Task<IReadOnlyList<ShopifyStockResponse>?> GetStockAsync(Guid companyId, ShopifyStockQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Müşterileri ID ile tekil veya e-posta/telefon/ad filtreleriyle cursor sayfalama ile listeler.
    /// </summary>
    Task<ShopifyCustomerPage?> GetCustomersAsync(Guid companyId, ShopifyCustomerQuery query, CancellationToken cancellationToken = default);
}
