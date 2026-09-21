using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.Item;

namespace Wms.Application.Services
{
    /// <summary>
    /// Ürün ekranlarının okuma servisi: liste ve tek ürünün tüm detayı. Kayıt yazmaz;
    /// tablo bazlı CRUD üretilmiş <c>IItemService</c>'tedir.
    /// </summary>
    public interface IWmsItemQueryService
    {
        /// <summary>Ürünleri filtreleyip sayfalar; satır başına görsel, varyant/barkod sayısı ve stok döner.</summary>
        Task<PagedResult<WmsItemListItem>> GetListAsync(WmsItemListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Ürünün kart, varyant, barkod, fiyat, öznitelik, not, stok ve sipariş bilgilerini getirir.</summary>
        Task<WmsItemDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
