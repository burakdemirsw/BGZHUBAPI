#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// Uygulamanın lisansı olmayan şirkette kullanıcısız çalışan işleri (arka plan işleri, gelen bildirimler), SMS'i ve AI'ı
    /// durdurur; şirketin lisansı süren diğer uygulamaları çalışmaya devam eder. Bitişten sonra Billing:GraceDays kadar beklenir,
    /// iptalde beklenmez. Hiç aboneliği olmamış şirket durdurulmaz. Panel ekranlarının kısıtlaması ayrıdır (<see cref="ISubscriptionOverviewService.CanUseAppAsync"/>).
    /// </summary>
    public interface ISubscriptionServiceGate
    {
        /// <summary>
        /// Uygulamanın işleri durdurulan şirketler. Lisanslar bir dakika önbelleklenir; okunamazsa boş döner (hiçbir şirket durmaz).
        /// </summary>
        /// <param name="appCode">İşin ait olduğu uygulama (AppCodes); lisansı ayrı satılmayan uygulamada null: süren herhangi bir lisans yeter.</param>
        Task<IReadOnlySet<Guid>> GetStoppedCompanyIdsAsync(string? appCode, CancellationToken cancellationToken = default);

        Task<bool> IsStoppedAsync(Guid companyId, string? appCode, CancellationToken cancellationToken = default);
    }
}
