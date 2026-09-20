using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Aras Kargo okuma (select) operasyonları.
/// </summary>
public interface IArasCargoService
{
    /// <summary>
    /// Aras Kargo gönderi takip bilgisini trackingNumber veya integrationCode ile çeker.
    /// </summary>
    Task<ArasTrackingResponse> GetTrackingAsync(Guid companyId, ArasTrackingQuery query, CancellationToken cancellationToken = default);
}
