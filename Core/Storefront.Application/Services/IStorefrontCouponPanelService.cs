using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>Kurala bağlı kupon (panel tarafı): ayarın denetlenmesi ve kuponun sitedeki durumu.</summary>
public interface IStorefrontCouponPanelService
{
    /// <summary>
    /// Ayarı denetleyip widget'a yazar (kaydetmez). Açılırken ya da kupon değişince kupon siteden okunur; bulunamayan, süresi
    /// dolmuş ya da kullanım hakkı bitmiş kuponla açılamaz.
    /// </summary>
    Task ApplyAsync(StorefrontWidget widget, Guid companyExtensionId, StorefrontCouponSetting setting, CancellationToken cancellationToken = default);

    /// <summary>Kuponun sitedeki durumu ve son 30 gündeki kullanımı. Siteye ulaşılamazsa neden Problem alanında döner.</summary>
    Task<StorefrontCouponStatusResponse> GetStatusAsync(Guid userId, StorefrontCouponStatusRequest request, CancellationToken cancellationToken = default);
}
