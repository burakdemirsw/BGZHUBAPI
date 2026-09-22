using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Modanisa sipariş ve ürün okuma, fiyat ve stok güncelleme operasyonları.
/// </summary>
public interface IModanisaService
{
    /// <summary>
    /// Modanisa siparişlerini tarih aralığı (en fazla 7 gün) ve filtrelerle getirir (ham JSON).
    /// </summary>
    Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, ModanisaOrderQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modanisa'ya gönderilen ürünleri ürün kodu, barkod, takip kodu, onay durumu ve tarihe göre getirir (ham JSON).
    /// </summary>
    Task<MarketplaceToolResult> GetProductsAsync(Guid companyId, ModanisaProductQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Varyant kodu veya barkod bazlı fiyat günceller. Yazma işlemidir; sonuç asenkron işlenir ve batchId döner.
    /// </summary>
    Task<MarketplaceToolResult> UpdatePriceAsync(Guid companyId, ModanisaUpdatePriceRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Varyant kodu veya barkod bazlı stok günceller. Yazma işlemidir; sonuç asenkron işlenir ve batchId döner.
    /// </summary>
    Task<MarketplaceToolResult> UpdateStockAsync(Guid companyId, ModanisaUpdateStockRequest request, CancellationToken cancellationToken = default);
}
