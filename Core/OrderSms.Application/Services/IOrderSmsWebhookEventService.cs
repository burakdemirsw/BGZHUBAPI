using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using OrderSms.Application.DTOs;

namespace OrderSms.Application.Services;

/// <summary>E-ticaret sitesinden gelen sipariş bildirimlerinin listesi (salt okuma).</summary>
public interface IOrderSmsWebhookEventService
{
    /// <summary>
    /// Filtreli sayfa; en yeni bildirim önce. SMS'e alınmayan (site seçili değil, durumu yok) ve reddedilen (kullanıcı adı /
    /// şifre hatalı) bildirimler de gelir.
    /// </summary>
    Task<PagedResult<OrderSmsWebhookEventResponse>> GetPagedAsync(Guid userId, OrderSmsWebhookEventPagedRequest request, CancellationToken cancellationToken = default);
}
