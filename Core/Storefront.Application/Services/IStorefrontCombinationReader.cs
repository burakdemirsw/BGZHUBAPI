using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>
/// Mağazanın sitesinde tanımladığı kombinleri okur. Her platform bir uygulama yazar; yazılmayan platformda kombin ayarı
/// açılamaz.
/// </summary>
public interface IStorefrontCombinationReader
{
    /// <summary>Eklentinin kodu (ExtensionDefinitions.Code), örn. "ticimax".</summary>
    string ProviderCode { get; }

    /// <summary>
    /// Ürünle aynı kombinde olan ürünlerin numaraları, sitedeki sırasıyla; ürünün kendisi dönmez. Kombini yoksa boş liste.
    /// Siteye ulaşılamazsa istisna fırlatır.
    /// </summary>
    Task<IReadOnlyList<string>> GetCombinedProductsAsync(Guid companyId, string productId, CancellationToken cancellationToken = default);
}
