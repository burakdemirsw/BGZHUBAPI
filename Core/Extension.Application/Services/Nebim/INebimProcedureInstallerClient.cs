using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// Nebim'deki kurucu prosedürü (<c>ai_install_object</c>) çalıştırır. Nesne oluşturabildiği için genel
/// <see cref="INebimIntegratorService.RunProcAsync"/> bu prosedürü reddeder; yalnız kurulum bu yoldan çağırır.
/// </summary>
public interface INebimProcedureInstallerClient
{
    /// <summary>Kurulum boyunca kullanılacak oturum; nesne başına yeni oturum açılmaz.</summary>
    Task<string> OpenSessionAsync(Guid companyId, CancellationToken cancellationToken = default);

    Task<string> RunInstallerAsync(Guid companyId, string sessionId, IReadOnlyList<NebimProcParameter> parameters, CancellationToken cancellationToken = default);
}
