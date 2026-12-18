using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sitenin ürün sayfasına hangi araçların düğmesinin konacağı ("Bedenimi Bul", "Gelince Haber Ver", "Ne Zaman Gelir?",
/// "Kombinini Gör", "Üzerimde Gör"); her araç kendi düğmesidir, düğmesi ayarlardan ayrı kapatılır. Araç sohbette kendi işlemiyle başlar (recommend_size, create_stock_alert, estimate_delivery,
/// show_combination, create_try_on; IsProductPage).
/// </summary>
public interface IStorefrontPageToolService
{
    /// <summary>Mağazada en az bir araç açık; değilse widget ürün sayfasında hiç sormaz.</summary>
    Task<bool> HasAnyAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bu üründe gösterilecek araçlar (StorefrontCodes.PageTools); ürün dizinde yoksa boş. Her sayfa açılışında çağrıldığı için yalnız
    /// ürün dizinine bakılır, site okunmaz.
    /// </summary>
    Task<IReadOnlyList<string>> FindToolsAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default);
}
