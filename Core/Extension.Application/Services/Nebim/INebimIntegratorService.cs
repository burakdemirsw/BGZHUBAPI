using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// Nebim Integrator servisi (IntegratorService/Connect + IntegratorService/post) istemcisi.
/// Bağlantı bilgileri şirketin "nebim" extension ayarlarından okunur.
/// </summary>
public interface INebimIntegratorService
{
    /// <summary>
    /// Integrator'a bağlanır ve SessionId döner.
    /// </summary>
    Task<string> ConnectAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Her çağrıda yeni session açarak JSON içeriği Integrator'a post eder ve ham yanıtı döner.
    /// </summary>
    Task<string> PostAsync(Guid companyId, string content, string operationName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Nebim tarafında tanımlı sorguyu (ProcName) parametreleriyle çalıştırır ve ham JSON sonucu döner.
    /// </summary>
    Task<string> RunProcAsync(Guid companyId, NebimRunProcRequest request, CancellationToken cancellationToken = default);
}
