using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Sürat Kargo okuma (select) operasyonları.
/// </summary>
public interface ISuratCargoService
{
    /// <summary>
    /// Sürat Kargo gönderi takip bilgisini referenceId ile çeker.
    /// </summary>
    Task<SuratTrackingResponse> GetTrackingAsync(Guid companyId, SuratTrackingQuery query, CancellationToken cancellationToken = default);
}
