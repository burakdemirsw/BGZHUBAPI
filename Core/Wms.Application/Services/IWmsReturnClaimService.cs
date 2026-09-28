using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Return;

namespace Wms.Application.Services
{
    /// <summary>
    /// Müşteriye açık iade akışı: siparişe iade talebi açar, açılmış talepleri listeler ve
    /// iade paketinin gönderilebileceği kargo şirketlerini döner.
    /// </summary>
    public interface IWmsReturnClaimService
    {
        /// <summary>
        /// Siparişe iade talebi açar. Sipariş sağlayıcıda doğrulanır; aynı sipariş için iptal edilmemiş
        /// bir talep varsa yenisi açılmaz (<c>WmsErrors.ReturnClaimAlreadyExists</c>).
        /// </summary>
        Task<WmsReturnClaimResultResponse> CreateAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CreateWmsReturnClaimRequest request,
            string? createdIp = null,
            CancellationToken cancellationToken = default);

        /// <summary>Siparişe açılmış iade taleplerini (ürün satırlarıyla) en yeniden eskiye listeler.</summary>
        Task<List<WmsReturnClaimListResponse>> GetByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>İade paketinin gönderilebileceği kargo şirketleri (aktif olanlar, sıralı).</summary>
        Task<List<WmsCargoCompanyResponse>> GetCargoCompaniesAsync(
            Guid companyId,
            CancellationToken cancellationToken = default);
    }
}
