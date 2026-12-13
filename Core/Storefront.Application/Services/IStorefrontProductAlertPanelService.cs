using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.ProductAlert;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: sohbette bırakılan "gelince haber ver" ve "fiyatı düşünce haber ver" istekleri (salt okunur). Yalnız kullanıcının
/// şirketinin kayıtları döner.
/// </summary>
public interface IStorefrontProductAlertPanelService
{
    /// <summary>İstekler, yeniden eskiye.</summary>
    Task<StorefrontProductAlertListResponse> GetListAsync(Guid userId, StorefrontProductAlertListRequest request, CancellationToken cancellationToken = default);

    /// <summary>Haber beklenen ürünler, en çok kişinin beklediği önce.</summary>
    Task<StorefrontProductAlertProductListResponse> GetProductsAsync(Guid userId, StorefrontProductAlertProductListRequest request, CancellationToken cancellationToken = default);
}
