using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Aras Kargo gönderi oluşturma, iptal ve takip operasyonları.
/// </summary>
public interface IArasCargoService
{
    /// <summary>
    /// Aras Kargo gönderi takip bilgisini trackingNumber veya integrationCode ile çeker.
    /// </summary>
    Task<ArasTrackingResponse> GetTrackingAsync(Guid companyId, ArasTrackingQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ortak kargo isteğinden gönderi oluşturur; deneme (başarılı/hatalı) CargoLogs'a yazılır.
    /// Firma reddederse AppErrors.CargoCreateFailed fırlatır.
    /// </summary>
    Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gönderiyi ReferenceId ile iptal eder; deneme (başarılı/hatalı) CargoLogs'a yazılır.
    /// Firma reddederse AppErrors.CargoCancelFailed fırlatır.
    /// </summary>
    Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default);
}
