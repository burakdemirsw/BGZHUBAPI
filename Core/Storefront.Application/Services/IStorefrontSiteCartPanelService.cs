using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: Siparişler → Sitedeki Sepetler (salt okunur). Sepetler şirketin bağlı e-ticaret sitesinden anlık okunur (veritabanına
/// yazılmaz); sohbeti kullanmayan ziyaretçilerinkiler de gelir. Sepet okunamayan sitede liste boş döner (IsSupported false).
/// </summary>
public interface IStorefrontSiteCartPanelService
{
    Task<StorefrontSiteCartListResponse> GetListAsync(Guid userId, StorefrontSiteCartListRequest request, CancellationToken cancellationToken = default);
}
