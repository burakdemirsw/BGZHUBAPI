using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Connection;

/// <summary>Nebim'e giden yol. Hangisinin kullanılacağını şirketin ayarı belirler (<see cref="NebimClient"/>).</summary>
public interface INebimConnectionChannel
{
    /// <summary><see cref="NebimConnectionMethods"/> kodlarından biri.</summary>
    string Method { get; }

    /// <summary>Kayıtlı bilgilerle bağlanır; oturumu olmayan yolda boş metin döner.</summary>
    Task<string> OpenSessionAsync(Guid companyId, MarketplaceCredentials credentials, CancellationToken cancellationToken);

    /// <param name="sessionId">Açık oturum; boşsa gerekiyorsa bu istek için yeni oturum açılır.</param>
    Task<string> RunProcAsync(Guid companyId, MarketplaceCredentials credentials, NebimRunProcRequest request, string? sessionId, CancellationToken cancellationToken);

    Task<string> PostAsync(Guid companyId, MarketplaceCredentials credentials, string content, string operationName, CancellationToken cancellationToken);

    Task<NebimInstallerCreation> TryCreateInstallerAsync(Guid companyId, MarketplaceCredentials credentials, string installerScript, CancellationToken cancellationToken);
}
