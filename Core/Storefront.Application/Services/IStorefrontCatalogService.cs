using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>
/// Ürün dizini (dbo.StorefrontCatalogProducts) senkronu. Platformların API'sinde ada göre arama olmadığı için
/// sohbet ürünleri bu yerel dizinde arar; dizin arka plan göreviyle güncel tutulur.
/// </summary>
public interface IStorefrontCatalogService
{
    /// <summary>Panel: kullanıcının şirketindeki widget'ın ürün dizini durumu; widget yoksa null.</summary>
    Task<StorefrontCatalogStatusResponse?> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Panel: ürün dizinini senkron sırasına alır; arka plan görevi birkaç dakika içinde çalıştırır.</summary>
    Task<StorefrontCatalogStatusResponse> RequestSyncAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Arka plan görevi: zamanı gelen (ya da sıraya alınan) eklentileri senkronlar.</summary>
    Task<IReadOnlyList<StorefrontCatalogSyncResult>> SyncDueAsync(CancellationToken cancellationToken = default);
}
