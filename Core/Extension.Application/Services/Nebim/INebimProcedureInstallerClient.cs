using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>Kurucu prosedürün API tarafından oluşturulma denemesinin sonucu.</summary>
public enum NebimInstallerCreation
{
    /// <summary>Bu bağlantı yolunda oluşturulamaz; Nebim sorumlusu kurulum dosyasını çalıştırır.</summary>
    NotSupported,

    Created,

    /// <summary>Bağlantıdaki kullanıcının nesne oluşturma yetkisi yok.</summary>
    PermissionDenied
}

/// <summary>
/// Nebim'deki kurucu prosedürü (<c>ai_install_object</c>) çalıştırır. Nesne oluşturabildiği için genel
/// <see cref="INebimClient.RunProcAsync"/> bu prosedürü reddeder; yalnız kurulum bu yoldan çağırır.
/// </summary>
public interface INebimProcedureInstallerClient
{
    /// <summary>Kurulum boyunca kullanılacak oturum; nesne başına yeni oturum açılmaz. Oturumu olmayan yolda boş döner.</summary>
    Task<string> OpenSessionAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Kurucu Nebim'de yoksa oluşturmayı dener.</summary>
    /// <param name="installerScript">Kurucunun GO ile ayrılmış kurulum metni.</param>
    Task<NebimInstallerCreation> TryCreateInstallerAsync(Guid companyId, string installerScript, CancellationToken cancellationToken = default);

    Task<string> RunInstallerAsync(Guid companyId, string sessionId, IReadOnlyList<NebimProcParameter> parameters, CancellationToken cancellationToken = default);
}
