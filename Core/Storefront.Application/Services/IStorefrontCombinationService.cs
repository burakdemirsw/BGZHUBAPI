using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Kombin ürünler: mağazanın sitesinde tanımladığı kombinler sohbette önerilir. Kombini asistan kurmaz, sitedeki tanımı okur.
/// </summary>
public interface IStorefrontCombinationService
{
    /// <summary>Mağaza ayarı açmış ve sitesinin kombinleri okunabiliyor.</summary>
    Task<bool> IsEnabledAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);

    /// <summary>Ürünün kombinindeki satıştaki ve stoktaki ürünler. Siteye ulaşılamazsa istisna fırlatır.</summary>
    Task<StorefrontCombination> FindAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sepete eklenen ürünün kombinindeki ürünlerin kartları; sepettekiler önerilmez. Ayar kapalıysa, kombin yoksa ya da site geç
    /// cevap verirse boş liste döner, hata fırlatmaz.
    /// </summary>
    Task<IReadOnlyList<StorefrontProductCard>> SuggestAsync(StorefrontWidget widget, Guid sessionId, string productId, CancellationToken cancellationToken = default);
}

/// <summary>Ürünün kombini. IsDefined: sitede kombini tanımlı; Products boşsa kombindeki ürünlerin hepsi tükenmiştir.</summary>
public sealed record StorefrontCombination(bool IsDefined, IReadOnlyList<StorefrontCatalogProductModel> Products);
