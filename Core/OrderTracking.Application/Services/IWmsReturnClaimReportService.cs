using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>İade talepleri raporu. Kullanıcı yalnız erişebildiği şirketin verisini okur.</summary>
    public interface IWmsReturnClaimReportService
    {
        /// <summary>Talep sayıları, nedenler, en çok iade edilen ürünler ve bedenler, ortalama sonuçlanma süresi.</summary>
        Task<WmsReturnClaimReportResponse> GetAsync(
            Guid userId,
            WmsReturnClaimReportRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Aralığın iade oranı. Sipariş sayısı e-ticaret sitesinden okunur; çok siparişli sitede uzun sürebilir.
        /// </summary>
        Task<WmsReturnClaimRateResponse> GetRateAsync(
            Guid userId,
            WmsReturnClaimReportRequest request,
            CancellationToken cancellationToken = default);
    }
}
