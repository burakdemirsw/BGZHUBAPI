using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Yurtiçi Kargo okuma (select) operasyonları.
/// </summary>
public interface IYurticiCargoService
{
    /// <summary>
    /// Yurtiçi Kargo gönderi takip bilgisini kargo barkodu ile çeker.
    /// </summary>
    Task<YurticiTrackingResponse> GetTrackingAsync(Guid companyId, YurticiTrackingQuery query, CancellationToken cancellationToken = default);
}
