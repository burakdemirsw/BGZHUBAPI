using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.CurrAcc;

namespace Wms.Application.Services
{
    /// <summary>
    /// Cari hesap ekranlarının okuma servisi: liste ve tek carinin tüm detayı. Kayıt yazmaz;
    /// tablo bazlı CRUD üretilmiş <c>ICurrAccService</c>'tedir.
    /// </summary>
    public interface IWmsCurrAccService
    {
        /// <summary>Cari hesapları filtreleyip sayfalar; satır başına iletişim, şehir ve sipariş özeti döner.</summary>
        Task<PagedResult<WmsCurrAccListItem>> GetListAsync(WmsCurrAccListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Carinin kart, iletişim, adres, öznitelik, sipariş istatistiği ve son siparişlerini getirir.</summary>
        Task<WmsCurrAccDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
