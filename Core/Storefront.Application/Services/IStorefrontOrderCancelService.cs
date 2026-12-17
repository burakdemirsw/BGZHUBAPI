using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Ziyaretçinin siparişini sohbetten iptal etmesi. Siparişin ziyaretçiye ait olduğunu ve telefonun doğrulandığını çağıran
/// (<see cref="IStorefrontOrderStatusService"/>) denetler; bu servis mağazanın kuralını ve siparişin durumunu uygular.
/// </summary>
public interface IStorefrontOrderCancelService
{
    /// <summary>
    /// Mağazanın iptal kuralı; mağaza iptali açmadıysa ya da platformda sohbetten iptal yapılamıyorsa null. Siparişlerin aşamasına
    /// bakılacaksa numaraları <paramref name="orderNumbers"/> ile verilir (talebi daha önce alınmış olanlar bulunur).
    /// </summary>
    Task<StorefrontOrderCancelPolicy?> GetPolicyAsync(
        StorefrontWidget widget, CancellationToken cancellationToken = default, IReadOnlyCollection<string>? orderNumbers = null);

    /// <summary>
    /// Siparişi iptal eder ya da iptal talebi açar, kaydeder ve mağazaya bildirir. Durumu uygun değilse siteye yazmaz, sonucu
    /// söyler. Siteye ulaşılamazsa hata fırlatır (ziyaretçi yeniden deneyebilir).
    /// </summary>
    Task<StorefrontOrderCancelOutcome> CancelAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontOrderCancelRequest request, CancellationToken cancellationToken = default);
}
