using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>
/// Sipariş kaynakları (siparişin siteye nereden geldiği): hangi kaynağın siparişlerine SMS gideceği. Pazaryerleri ve
/// siparişlerde ilk kez görülen kaynaklar, şirket açana kadar kapalıdır.
/// </summary>
public interface IOrderSmsChannelService
{
    /// <summary>Ayarda seçili e-ticaret sitesinin bilinen ve siparişlerde görülen kaynakları.</summary>
    Task<OrderSmsChannelsResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Seçili sitede bir kaynağın SMS'ini açar / kapatır.</summary>
    Task<OrderSmsChannelResponse> SaveAsync(Guid userId, SaveOrderSmsChannelRequest request, CancellationToken cancellationToken = default);
}
