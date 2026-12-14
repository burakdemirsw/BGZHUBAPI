using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.Services;

/// <summary>Kuponu sitenin kendisinden okur. Her platform bir uygulama yazar; yazılmayan platformda asistan kupon vermez.</summary>
public interface IStorefrontCouponReader
{
    /// <summary>Eklentinin kodu (ExtensionDefinitions.Code), örn. "ticimax".</summary>
    string ProviderCode { get; }

    /// <summary>Kuponun sitedeki güncel hâli; böyle bir kupon yoksa null. Siteye ulaşılamazsa istisna fırlatır.</summary>
    Task<StorefrontSiteCoupon?> FindAsync(Guid companyId, string code, CancellationToken cancellationToken = default);
}
