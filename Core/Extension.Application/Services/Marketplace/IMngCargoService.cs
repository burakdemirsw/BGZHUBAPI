using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// MNG Kargo okuma (select) operasyonları.
/// </summary>
public interface IMngCargoService
{
    /// <summary>
    /// MNG Kargo gönderi durumunu shipmentId ile çeker.
    /// </summary>
    Task<MngPackageStatusResponse> GetPackageStatusAsync(Guid companyId, MngPackageStatusQuery query, CancellationToken cancellationToken = default);
}
