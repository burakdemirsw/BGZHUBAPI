using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Birlikte alınan ürünler: sitenin siparişlerinden çıkarılır, sepete ürün eklenince önerilir.</summary>
public interface IStorefrontProductPairService
{
    /// <summary>Birlikte alınan ürünleri çıkarılacak widget'lar: ayarı açık, hiç hesaplanmamış ya da hesabı eskimiş.</summary>
    Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default);

    /// <summary>Sitenin son siparişlerini okuyup birlikte alınan ürünleri yeniden yazar. Platform desteklenmiyorsa false.</summary>
    Task<bool> RefreshAsync(Guid widgetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünle birlikte alınan, satıştaki ve stoktaki ürünlerin kartları, en uygunu önce. Ürünün kendisiyle alınan yoksa aynı
    /// kategorideki ürünlerle birlikte alınanlar döner. Sepettekiler önerilmez. Öneri bulunamaması ya da sitenin geç
    /// cevap vermesi hata değildir; boş liste döner.
    /// </summary>
    Task<IReadOnlyList<StorefrontProductCard>> SuggestAsync(StorefrontWidget widget, Guid sessionId, string productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün için önerilebilecek, dizinde stoklu ürün var mı (SuggestAsync'in adayları; site okunmaz, sonuç 10 dk saklanır). Ürün
    /// sayfasındaki "Kombinini Gör" düğmesi buna göre gösterilir.
    /// </summary>
    Task<bool> HasSuggestionsAsync(StorefrontWidget widget, string productId, CancellationToken cancellationToken = default);
}
