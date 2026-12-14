using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>
/// Sitenin geçmiş siparişlerinde hangi ürünlerin birlikte alındığını okur. Her platform bir uygulama yazar; yazılmayan
/// platformda birlikte alınan ürün önerilmez.
/// </summary>
public interface IStorefrontOrderHistoryReader
{
    /// <summary>Eklentinin kodu (ExtensionDefinitions.Code), örn. "ticimax".</summary>
    string ProviderCode { get; }

    /// <summary>
    /// Verilen tarihten (UTC) bugüne en yeni siparişlerin ürün numaraları, sipariş başına bir liste; iptal edilen sipariş
    /// sayılmaz. Siteye ulaşılamazsa istisna fırlatır.
    /// </summary>
    Task<IReadOnlyList<IReadOnlyList<string>>> GetOrderedProductsAsync(Guid companyId, DateTime since, int maxOrders, CancellationToken cancellationToken = default);
}
