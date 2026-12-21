using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Shopify'da tek siparişi müşterinin gördüğü numarasıyla okuma ve iptal etme. Siteye ulaşılamazsa istisna fırlatır; sipariş
/// bulunamamış gibi davranılmaz.
/// </summary>
public interface IShopifyOrderService
{
    /// <summary>
    /// Numarasıyla sipariş ("#1001" ya da "1001"); yoksa null. Uygulamaya <c>read_all_orders</c> izni verilmediyse Shopify 60 günden
    /// eski siparişi göstermez.
    /// </summary>
    Task<ShopifySiteOrder?> FindOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Son değişme tarihi aralıkta (UTC, iki uç dahil) olan siparişler, en son değişenden başlayarak, sayfa sayfa (<paramref name="after"/>:
    /// önceki sayfanın <see cref="ShopifySiteOrderPage.EndCursor"/>'ı). Satırlar okunmaz: <see cref="ShopifySiteOrder.Lines"/> boştur.
    /// </summary>
    /// <param name="pageSize">Sayfa başına sipariş (1-25).</param>
    Task<ShopifySiteOrderPage> ListUpdatedOrdersAsync(
        Guid companyId,
        DateTime updatedFromUtc,
        DateTime updatedToUtc,
        string? after,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişi iptale gönderir: stok geri eklenir, ödenmiş tutar iade edilmez, müşteriye Shopify'dan e-posta gitmez. Shopify iptali
    /// sırayla yapar; bittiği siparişin yeniden okunmasıyla anlaşılır (<see cref="ShopifySiteOrder.CancelledAt"/>). Kabul edilmezse
    /// <see cref="ShopifyRequestRejectedException"/>.
    /// </summary>
    Task CancelOrderAsync(Guid companyId, string orderId, string staffNote, CancellationToken cancellationToken = default);

    /// <summary>Bağlantının sipariş değiştirme (<c>write_orders</c>) izni var mı?</summary>
    Task<bool> CanWriteOrdersAsync(Guid companyId, CancellationToken cancellationToken = default);
}
