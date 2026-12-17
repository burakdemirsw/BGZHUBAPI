using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nda onaylanan siparişler (salt okunur). Şirket oturumdaki kullanıcıdan çözülür; başka
/// şirketin siparişi bulunamadı (STOREFRONT_023) sayılır. Siparişi açan servis <see cref="IStorefrontOrderPlacementService"/>'tir.
/// </summary>
public interface IStorefrontOrderPanelService
{
    Task<StorefrontOrderListResponse> GetListAsync(Guid userId, StorefrontOrderListRequest request, CancellationToken cancellationToken = default);

    Task<StorefrontOrderDetailResponse> GetDetailAsync(Guid userId, StorefrontOrderIdRequest request, CancellationToken cancellationToken = default);
}
