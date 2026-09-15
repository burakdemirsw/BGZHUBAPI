using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;

namespace Application.Services.Marketplace;

/// <summary>
/// Hepsijet Kargo okuma (select) operasyonları.
/// </summary>
public interface IHepsijetCargoService
{
    /// <summary>
    /// Hepsijet gönderi takip bilgisini barkod ile çeker.
    /// </summary>
    Task<HepsijetTrackingResponse> GetTrackingAsync(Guid companyId, HepsijetTrackingQuery query, CancellationToken cancellationToken = default);
}
