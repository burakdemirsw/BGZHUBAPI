using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Return;

namespace Wms.Application.Services
{
    /// <summary>
    /// İade talebi ekranının kod tablosu okumaları: iade sebepleri ve iade sonrası yapılacak işlemler.
    /// Yalnızca aktif satırlar, sıralarına göre döner.
    /// </summary>
    public interface IWmsReturnCatalogQueryService
    {
        /// <summary>Şirketin tanımladığı iade sebepleri (dbo.WmsReturnReasons).</summary>
        Task<List<WmsReturnReasonOptionResponse>> GetReturnReasonsAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>Şirketin tanımladığı iade sonrası işlemler (dbo.WmsAfterReturnActions).</summary>
        Task<List<WmsAfterReturnActionOptionResponse>> GetAfterReturnActionsAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>İade talebi açılmadan önce okunması gereken maddeler (sıralı).</summary>
        Task<List<WmsBeforeClaimInstructionResponse>> GetBeforeClaimInstructionsAsync(
            Guid companyId,
            CancellationToken cancellationToken = default);
    }
}
