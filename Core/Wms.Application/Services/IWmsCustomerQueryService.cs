using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.Customer;

namespace Wms.Application.Services
{
    /// <summary>
    /// Müşteri ekranlarının okuma servisi: liste ve tek müşterinin tüm detayı. Kayıt yazmaz;
    /// tablo bazlı CRUD üretilmiş <c>ICustomerService</c>'tedir.
    /// </summary>
    public interface IWmsCustomerQueryService
    {
        /// <summary>Müşterileri filtreleyip sayfalar; satır başına iletişim, şehir ve sipariş özeti döner.</summary>
        Task<PagedResult<WmsCustomerListItem>> GetListAsync(WmsCustomerListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Müşterinin kart, iletişim, adres, öznitelik, sipariş istatistiği ve son siparişlerini getirir.</summary>
        Task<WmsCustomerDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
