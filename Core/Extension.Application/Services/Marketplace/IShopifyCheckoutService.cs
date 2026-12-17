using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Shopify'da yarım kalan ödemeler ve sahiplerinin durumu (izin: <c>read_orders</c>, <c>read_customers</c>). Siteye ulaşılamazsa
/// istisna fırlatır; kayıt yokmuş gibi davranılmaz.
/// </summary>
public interface IShopifyCheckoutService
{
    /// <summary>Verilen aralıkta (UTC) başlamış, tamamlanmamış ödemeler; en yenisi önce. Devam adresi okunmaz.</summary>
    Task<IReadOnlyList<ShopifyCheckout>> GetAbandonedCheckoutsAsync(Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default);

    /// <summary>Ödemenin güncel hâli, devam adresiyle birlikte; yoksa null.</summary>
    Task<ShopifyCheckout?> GetCheckoutAsync(Guid companyId, string checkoutId, CancellationToken cancellationToken = default);

    /// <summary>Müşteri (kimliği yoksa e-postası) bu andan sonra geçerli bir sipariş vermiş mi.</summary>
    Task<bool> HasOrderAfterAsync(Guid companyId, string? customerId, string? email, DateTime afterUtc, CancellationToken cancellationToken = default);

    /// <summary>Müşteri mağazada SMS almayı kabul etmiş mi.</summary>
    Task<bool> HasSmsConsentAsync(Guid companyId, string customerId, CancellationToken cancellationToken = default);

    /// <summary>Mağazanın müşteriye açık adresi (https://…).</summary>
    Task<string?> GetStoreUrlAsync(Guid companyId, CancellationToken cancellationToken = default);
}
