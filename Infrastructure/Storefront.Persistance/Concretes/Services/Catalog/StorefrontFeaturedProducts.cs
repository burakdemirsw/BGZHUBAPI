using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Sohbetin açılışında fotoğraf kartı olarak duran ürünler (Cam teması). Dizine en son eklenen, stokta ve görseli olan
/// ürünlerden her ziyarette rastgele iki tanesi seçilir. Ayar her sayfa açılışında okunduğu için aday liste sunucuda
/// önbellekte tutulur; stok değişimi ve yeni ürün en geç önbellek süresinde yansır.
/// </summary>
public sealed class StorefrontFeaturedProducts(IStorefrontCatalogRepository catalogRepository, IMemoryCache cache)
{
    /// <summary>Kartta gösterilen ürün sayısı.</summary>
    private const int ShownCount = 2;
    /// <summary>Seçimin yapıldığı aday sayısı: ziyaretçiler hep aynı iki ürünü görmesin.</summary>
    private const int CandidateCount = 12;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    public async Task<IReadOnlyList<StorefrontFeaturedProductResponse>> GetAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
    {
        var key = $"storefront:featured:{widget.CompanyExtensionId}";
        if (!cache.TryGetValue(key, out IReadOnlyList<StorefrontCatalogShowcaseRow>? candidates) || candidates is null)
        {
            candidates = await catalogRepository.GetShowcaseAsync(widget.CompanyExtensionId, CandidateCount, cancellationToken);
            cache.Set(key, candidates, CacheDuration);
        }

        return candidates
            .OrderBy(_ => Random.Shared.Next())
            .Take(ShownCount)
            .Select(c => new StorefrontFeaturedProductResponse(c.Name, c.ImageUrl))
            .ToList();
    }
}
