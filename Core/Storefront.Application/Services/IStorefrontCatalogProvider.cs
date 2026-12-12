using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>
/// E-ticaret platformundan ürün okuyan uyarlayıcı. Her platform bir uygulama yazar ve DI'a bu arayüzle kaydedilir;
/// doğru uygulama eklentinin sağlayıcı koduyla (<see cref="ProviderCode"/>) seçilir. Hata olursa istisna fırlatır.
/// </summary>
public interface IStorefrontCatalogProvider
{
    /// <summary>Eklentinin kodu (ExtensionDefinitions.Code), örn. "ticimax".</summary>
    string ProviderCode { get; }

    /// <summary>Ürünlerin bir sayfası (aktif ve pasif); sayfa boyutundan az dönerse son sayfadır.</summary>
    Task<IReadOnlyList<StorefrontCatalogProductModel>> GetPageAsync(Guid companyId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Tek ürün, canlı fiyat ve stokla; bulunamazsa null.</summary>
    Task<StorefrontCatalogProductModel?> GetProductAsync(Guid companyId, string externalProductId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün görselinin sitedeki küçük kopyasının adresi; resimle arama taraması bunu indirir (asıl görsel onlarca kat büyüktür).
    /// Platformda küçük kopya yoksa ya da adres tanınmıyorsa aynı adres döner.
    /// </summary>
    string GetSmallImageUrl(string imageUrl);
}
