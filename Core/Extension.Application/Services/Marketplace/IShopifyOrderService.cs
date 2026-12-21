using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Shopify'da tek siparişi müşterinin gördüğü numarasıyla okuma, iptal etme ve sohbetten ödemesi beklenen sipariş açma. Siteye
/// ulaşılamazsa istisna fırlatır; sipariş bulunamamış gibi davranılmaz.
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

    /// <summary>
    /// Bağlantının API sürümünde sipariş açma (<c>orderCreate</c>) var mı? Eski sürümde yoktur. Sürüm okunamazsa null (sipariş
    /// açılırken anlaşılır).
    /// </summary>
    Task<bool?> SupportsOrderCreateAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Telefonu (+905XXXXXXXXX), yoksa e-postası bu olan müşterinin kimliği (gid); bulunamazsa null.</summary>
    Task<string?> FindCustomerIdAsync(Guid companyId, string phone, string? email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ödemesi beklenen siparişi açar: stok düşer, müşteriye Shopify'dan e-posta gitmez. Shopify kabul etmezse
    /// <see cref="ShopifyRequestRejectedException"/> (sipariş açılmamıştır); bağlantı koparsa öteki istisnalar (açılmış olabilir).
    /// </summary>
    Task<ShopifyCreatedOrder> CreateOrderAsync(Guid companyId, ShopifyOrderCreateRequest request, CancellationToken cancellationToken = default);

    /// <summary>Siparişin ödeme durumu, kimliğiyle (gid); sipariş yoksa null.</summary>
    Task<ShopifyOrderPaymentState?> GetOrderPaymentStateAsync(Guid companyId, string orderId, CancellationToken cancellationToken = default);
}
