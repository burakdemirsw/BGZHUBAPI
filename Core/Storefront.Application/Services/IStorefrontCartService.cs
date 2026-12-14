using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbet oturumunun sepeti (dbo.StorefrontCarts). Fiyat ve stok her eklemede dış sistemden canlı okunur;
/// istekten fiyat alınmaz. Oturum başına tek açık sepet vardır, ilk eklemede açılır.
/// </summary>
public interface IStorefrontCartService
{
    /// <summary>Ürünü (varyantı) sepete ekler; aynı varyant varsa adedini artırır.</summary>
    Task<StorefrontCartAddedCard> AddAsync(StorefrontWidget widget, StorefrontChatSession session, string productId, string? variantId, int quantity, CancellationToken cancellationToken = default);

    /// <summary>Satırın adedini değiştirir; 0 satırı çıkarır. Artışta stok canlı kontrol edilir.</summary>
    Task<StorefrontCartCard> UpdateQuantityAsync(StorefrontWidget widget, StorefrontChatSession session, Guid lineId, int quantity, CancellationToken cancellationToken = default);

    /// <summary>Satırı sepetten çıkarır.</summary>
    Task<StorefrontCartCard> RemoveAsync(StorefrontChatSession session, Guid lineId, CancellationToken cancellationToken = default);

    /// <summary>Açık sepetin kartı (sepet yoksa boş kart).</summary>
    Task<StorefrontCartCard> GetCartAsync(StorefrontChatSession session, CancellationToken cancellationToken = default);

    /// <summary>Açık sepetin satırları, varyantın sitedeki kimliğiyle (sepet yoksa boş). Widget sitenin sepetini bunlara eşitler.</summary>
    Task<IReadOnlyList<StorefrontSiteCartLine>> GetSiteLinesAsync(StorefrontChatSession session, CancellationToken cancellationToken = default);
}
