#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Aboneliği biten şirkette kullanıcısız çalışan işleri (arka plan işleri, gelen bildirimler) ve SMS'i durdurur. Bitişten
    /// sonra Billing:GraceDays kadar beklenir; iptalde beklenmez. Hiç aboneliği olmamış şirket durdurulmaz. Panel ekranlarının
    /// kısıtlaması ayrıdır (<see cref="ISubscriptionOverviewService.CanUseAppAsync"/>).
    /// </summary>
    public interface ISubscriptionServiceGate
    {
        /// <summary>İşleri durdurulan şirketler. Bir dakika önbelleklenir; okunamazsa boş döner (hiçbir şirket durmaz).</summary>
        Task<IReadOnlySet<Guid>> GetStoppedCompanyIdsAsync(CancellationToken cancellationToken = default);

        Task<bool> IsStoppedAsync(Guid companyId, CancellationToken cancellationToken = default);
    }
}
