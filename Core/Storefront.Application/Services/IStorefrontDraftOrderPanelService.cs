using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: taslak siparişler (salt okunur) — sohbette sepete ürün eklenmiş ama sipariş onaylanmamış sepetler. Sipariş kaydı
/// açılmış sepet (gönderimi başarısız olsa da) burada değil Siparişler'de görünür. Başka şirketin taslağı bulunamadı
/// (STOREFRONT_024) sayılır.
/// </summary>
public interface IStorefrontDraftOrderPanelService
{
    Task<StorefrontDraftOrderListResponse> GetListAsync(Guid userId, StorefrontDraftOrderListRequest request, CancellationToken cancellationToken = default);

    Task<StorefrontDraftOrderDetailResponse> GetDetailAsync(Guid userId, StorefrontOrderIdRequest request, CancellationToken cancellationToken = default);
}
