using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: müşterilerin sohbetten iptal ettiği siparişler (Siparişler → İptaller, salt okunur). Şirket oturumdaki kullanıcıdan
/// çözülür. İptali yapan servis <see cref="IStorefrontOrderCancelService"/>'tir.
/// </summary>
public interface IStorefrontOrderCancellationPanelService
{
    Task<StorefrontOrderCancellationListResponse> GetListAsync(
        Guid userId, StorefrontOrderCancellationListRequest request, CancellationToken cancellationToken = default);
}
