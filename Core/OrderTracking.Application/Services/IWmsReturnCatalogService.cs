using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// İade talebi ekranının kod tablosu okumaları: iade sebepleri ve iade sonrası yapılacak işlemler.
    /// Yalnızca aktif satırlar, sıralarına göre döner.
    /// </summary>
    public interface IWmsReturnCatalogService
    {
        /// <summary>Şirketin tanımladığı iade sebepleri (dbo.WmsReturnClaimReasons).</summary>
        Task<List<WmsReturnClaimReasonOptionResponse>> GetReturnReasonsAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>İade sonrası işlem seçenekleri (dbo.WmsAfterReturnClaimActions; tüm şirketler için ortak).</summary>
        Task<List<WmsAfterReturnClaimActionOptionResponse>> GetAfterReturnActionsAsync(CancellationToken cancellationToken = default);

        /// <summary>İade talebi açılmadan önce okunması gereken maddeler (sıralı).</summary>
        Task<List<WmsBeforeReturnClaimInstructionResponse>> GetBeforeClaimInstructionsAsync(
            Guid companyId,
            CancellationToken cancellationToken = default);
    }
}
