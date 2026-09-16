using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Trendyol okuma (select) operasyonları.
/// </summary>
public interface ITrendyolService
{
    /// <summary>
    /// Trendyol siparişlerini filtre parametreleriyle çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol siparişlerini tarih aralığına göre çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da sipariş numarasına göre sipariş çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da paket numarasına göre sipariş/paket çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol onaylı ürünlerin stok ve fiyat bilgilerini filtre parametreleriyle çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetProductsInventoryAndPriceAsync(Guid companyId, TrendyolProductInventoryQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trendyol'da barkoda göre ürün temel bilgisini (onay/arşiv durumu, contentId) çeker.
    /// </summary>
    Task<MarketplaceToolResult> GetProductBaseByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);
}
