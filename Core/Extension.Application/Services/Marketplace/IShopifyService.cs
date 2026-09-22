using System;
using System.Collections.Generic;
using System.Text.Json;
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
    /// Ürün koduna (varyant SKU) uyan ürün kartlarını tüm varyantlarıyla getirir. Tam eşleşme yoksa
    /// kod model kodu kabul edilip SKU öneki ile aranır. Hata durumunda null döner.
    /// </summary>
    Task<IReadOnlyList<ShopifyProduct>?> GetProductsByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkoda uyan ürün kartını tüm varyantlarıyla getirir. Hata durumunda null döner.
    /// </summary>
    Task<IReadOnlyList<ShopifyProduct>?> GetProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Güncellenme veya oluşturulma tarihine göre ürün kartlarını tüm varyantlarıyla, cursor sayfalama ile getirir.
    /// </summary>
    Task<ShopifyProductPage?> GetProductsByDateRangeAsync(Guid companyId, ShopifyProductDateRangeQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Barkod veya ürün koduna göre varyantların lokasyon bazlı stok bilgisini çeker.
    /// </summary>
    Task<IReadOnlyList<ShopifyStockResponse>?> GetStockAsync(Guid companyId, ShopifyStockQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Müşterileri ID ile tekil veya e-posta/telefon/ad filtreleriyle cursor sayfalama ile listeler.
    /// </summary>
    Task<ShopifyCustomerPage?> GetCustomersAsync(Guid companyId, ShopifyCustomerQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ham GraphQL sorgusunu Shopify Admin API'sinde çalıştırır ve yanıtın <c>data</c> bölümünü olduğu gibi döner.
    /// Mutation yalnızca <see cref="GraphQlQueryRequest.AllowMutation"/> true ise çalışır.
    /// </summary>
    Task<JsonElement?> ExecuteGraphQlAsync(Guid companyId, GraphQlQueryRequest request, CancellationToken cancellationToken = default);
}
