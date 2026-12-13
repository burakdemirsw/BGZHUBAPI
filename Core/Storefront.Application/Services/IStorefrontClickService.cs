using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Sitedeki sohbet düğmesine, yönlendirmelere ve ürün düğmelerine yapılan tıklamalar: kaydı ve panele özeti.</summary>
public interface IStorefrontClickService
{
    /// <summary>
    /// Tıklamayı yazar. Yönlendirmenin türü ve yazısı istekten değil widget'ın ayarından alınır; ayarda karşılığı olmayan
    /// tıklama (kaldırılmış yönlendirme, uydurma adres) sessizce atlanır.
    /// </summary>
    Task RecordAsync(StorefrontWidget widget, StorefrontClickRequest request, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının şirketinin dönemdeki tıklamaları.</summary>
    Task<StorefrontClickStatsResponse> GetStatsAsync(Guid userId, StorefrontClickStatsRequest request, CancellationToken cancellationToken = default);
}
