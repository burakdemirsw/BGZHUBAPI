using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>
/// Ürün bildirimi gönderebilen platformun uyarlayıcısı: bildirimdeki bilgiyle (ürün no, stok kodu, barkod) ürünü siteden okur.
/// </summary>
public interface IStorefrontProductLookupProvider
{
    /// <summary>Eklentinin kodu (ExtensionDefinitions.Code), örn. "ticimax".</summary>
    string ProviderCode { get; }

    /// <summary>Ürün sitede yoksa null; site okunamazsa istisna fırlatır.</summary>
    Task<StorefrontCatalogProductModel?> FindProductAsync(Guid companyId, StorefrontProductLookup lookup, CancellationToken cancellationToken = default);
}
