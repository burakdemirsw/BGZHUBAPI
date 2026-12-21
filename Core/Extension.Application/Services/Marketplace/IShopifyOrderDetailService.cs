using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Shopify siparişinin müşterisi, ürünleri ve etiketleri; mağazanın sipariş sayısı. Sipariş <see cref="IShopifyOrderService"/> ile
/// numarasından okunur, buradaki işlemler onun <see cref="ShopifySiteOrder.Id"/>'siyle çalışır. Her işlem ayrı izin istediği için
/// ayrı sorgudur: bağlantıda bir izin eksikse yalnız o işlem hata verir. Siteye ulaşılamazsa istisna fırlatılır.
/// </summary>
public interface IShopifyOrderDetailService
{
    /// <summary>Siparişin bağlı olduğu müşterinin kimliği (gid); müşterisiz siparişte null. İzin: <c>read_customers</c>.</summary>
    Task<string?> GetCustomerIdAsync(Guid companyId, string orderId, CancellationToken cancellationToken = default);

    /// <summary>Sipariş satırlarının ürünü ve varyantı. İzin: <c>read_products</c>.</summary>
    Task<IReadOnlyList<ShopifyOrderLineProduct>> GetLineProductsAsync(Guid companyId, string orderId, CancellationToken cancellationToken = default);

    /// <summary>Siparişin etiketleri. İzin: <c>read_orders</c>.</summary>
    Task<IReadOnlyList<string>> GetTagsAsync(Guid companyId, string orderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişe etiket ekler (<c>tagsAdd</c>); olan etiket ikinci kez eklenmez. İzin: <c>write_orders</c>. Shopify kabul etmezse
    /// <see cref="ShopifyRequestRejectedException"/>.
    /// </summary>
    Task AddTagsAsync(Guid companyId, string orderId, IReadOnlyCollection<string> tags, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişten etiket çıkarır (<c>tagsRemove</c>); olmayan etiket yok sayılır. İzin: <c>write_orders</c>. Shopify kabul etmezse
    /// <see cref="ShopifyRequestRejectedException"/>.
    /// </summary>
    Task RemoveTagsAsync(Guid companyId, string orderId, IReadOnlyCollection<string> tags, CancellationToken cancellationToken = default);

    /// <summary>
    /// Aralıkta (UTC, bitiş hariç) verilmiş, iptal edilmemiş siparişlerin sayısı (<c>ordersCount</c>). Shopify sayıyı kesin
    /// veremezse null döner. İzin: <c>read_orders</c>; 60 günden eski siparişler için <c>read_all_orders</c>.
    /// </summary>
    Task<int?> CountOrdersAsync(Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default);
}
