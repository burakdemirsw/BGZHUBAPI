using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.Item;

namespace Wms.Application.Services
{
    /// <summary>
    /// Ürün ekranlarının okuma servisi: liste ve tek ürünün tüm detayı. Kayıt yazmaz; ürün kartını ve sekmelerini
    /// <c>IWmsItemCardService</c> ve kardeşleri yazar.
    /// </summary>
    public interface IWmsItemService
    {
        /// <summary>Ürünleri filtreleyip sayfalar; satır başına görsel, varyant/barkod sayısı ve stok döner.</summary>
        Task<PagedResult<WmsItemListItem>> GetListAsync(WmsItemListRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Ürünün kart, açıklama, varyant, barkod, fiyat (geçmiş + bugün geçerli), görsel, öznitelik, not, hiyerarşi ve benzer ürün bilgilerini
        /// getirir. Depo stoğu ve siparişler detayda yoktur; stok yalnız ürün ve varyant toplamı olarak döner.
        /// </summary>
        Task<WmsItemDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
