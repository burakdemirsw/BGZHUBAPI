using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: asistanın tanıdığı ürünlerin listesi (dbo.StorefrontCatalogProducts, salt okunur). Yalnız kullanıcının
/// şirketindeki asistanın bağlı olduğu e-ticaret sitesinin ürünleri döner. Sohbetteki canlı ürün okuma
/// <see cref="IStorefrontProductService"/>'tedir.
/// </summary>
public interface IStorefrontProductPanelService
{
    Task<StorefrontProductListResponse> GetListAsync(Guid userId, StorefrontProductListRequest request, CancellationToken cancellationToken = default);
}
