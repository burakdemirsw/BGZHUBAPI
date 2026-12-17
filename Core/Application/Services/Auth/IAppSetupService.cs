#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Uygulama kurulumunun bitişi. Kurulum durumu saklanmaz; bitince şirketin yöneticilerine uygulama başına bir kez mail
    /// yazılır (Baştan Kur'dan sonra yeniden gitmez).
    /// </summary>
    public interface IAppSetupService
    {
        /// <summary>Panelde kurulum sihirbazını bitiren kullanıcı bildirir; uygulamaya erişimi yoksa hata.</summary>
        Task ReportCompletedAsync(Guid userId, string? appCode, CancellationToken cancellationToken = default);

        /// <summary>Sihirbazı olmayan uygulama kurulumun bittiğini kendisi bildirir. Hata fırlatmaz; kayıttan sonra çağrılır.</summary>
        Task NotifyCompletedAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default);
    }
}
