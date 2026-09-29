using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.Order;

namespace Wms.Application.Services
{
    /// <summary>
    /// Sipariş ekranlarının okuma servisi: liste ve tek siparişin tüm detayı. Kayıt yazmaz;
    /// tablo bazlı CRUD üretilmiş <c>IOrderService</c>'tedir.
    /// </summary>
    public interface IWmsOrderQueryService
    {
        /// <summary>Siparişleri filtreleyip sayfalar; satır başına müşteri, kargo, ödeme ve tutar özeti döner.</summary>
        Task<PagedResult<WmsOrderListItem>> GetListAsync(WmsOrderListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Siparişin başlık, müşteri, adres, satır, ödeme, kargo, fatura ve iade bilgilerini getirir.</summary>
        Task<WmsOrderDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
