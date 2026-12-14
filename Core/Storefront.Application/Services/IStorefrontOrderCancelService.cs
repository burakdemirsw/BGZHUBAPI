using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Ziyaretçinin siparişini sohbetten iptal etmesi. Siparişin ziyaretçiye ait olduğunu ve telefonun doğrulandığını çağıran
/// (<see cref="IStorefrontOrderStatusService"/>) denetler; bu servis mağazanın kuralını ve siparişin aşamasını uygular.
/// </summary>
public interface IStorefrontOrderCancelService
{
    /// <summary>
    /// Mağazanın iptal kuralı; mağaza iptali açmadıysa ya da platformda sohbetten iptal yapılamıyorsa null.
    /// </summary>
    Task<StorefrontOrderCancelPolicy?> GetPolicyAsync(StorefrontWidget widget, CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişi iptal eder ya da iptal talebi durumuna alır, kaydeder ve mağazaya bildirir. Aşaması uygun değilse siteye yazmaz, sonucu
    /// söyler. Siteye ulaşılamazsa hata fırlatır (ziyaretçi yeniden deneyebilir).
    /// </summary>
    Task<StorefrontOrderCancelOutcome> CancelAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontOrderCancelRequest request, CancellationToken cancellationToken = default);
}
