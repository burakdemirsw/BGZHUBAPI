using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// İade talebinde sitedeki siparişin hangi duruma geçeceği (<c>dbo.WmsReturnClaimOrderStatusSettings</c>, şirket + site).
    /// Panel ayarlarının bir bölümüdür: kullanıcının şirkete erişimini çağıran
    /// (<see cref="IWmsOrderTrackingPanelSettingService"/>) doğrular.
    /// </summary>
    public interface IWmsReturnClaimOrderStatusSettingService
    {
        /// <summary>Uygulamada kullanılan sitelerin ayarları, site sırasıyla.</summary>
        Task<List<WmsReturnClaimOrderStatusSettingResponse>> GetAsync(
            Guid companyId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Ayarları doğrular ve izlenen bağlama işler; yazma çağıranın SaveChanges'indedir. Hiç açılmamış site için satır
        /// açılmaz.
        /// </summary>
        Task ApplyAsync(
            Guid userId,
            Guid companyId,
            IReadOnlyCollection<SaveWmsReturnClaimOrderStatusSettingRequest> settings,
            CancellationToken cancellationToken = default);
    }
}
