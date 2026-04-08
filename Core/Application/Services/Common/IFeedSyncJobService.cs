using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ImageSearch;

namespace Application.Services
{
    /// <summary>
    /// CompanyId bazında feed senkronizasyon işlemlerinin başlatılması ve takibi.
    /// </summary>
    public interface IFeedSyncJobService
    {
        /// <summary>
        /// Yeni sync+index işlemi başlatır. Aynı company için aktif iş varsa mevcut job'ı döner.
        /// </summary>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Integration tablosu ID (referans).</param>
        /// <param name="integrationUserId">IntegrationUsers tablosu ID (Product FK).</param>
        /// <param name="feedUrl">Feed URL.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Oluşturulan job bilgisi.</returns>
        Task<FeedSyncJobResponse> StartSyncJobAsync(
            Guid companyId,
            Guid integrationId,
            Guid integrationUserId,
            string feedUrl,
            CancellationToken ct = default);

        /// <summary>
        /// CompanyId bazında aktif/son job durumunu döner.
        /// </summary>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Job durumu. Yoksa null.</returns>
        Task<FeedSyncJobResponse?> GetLatestJobAsync(
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default);
    }
}
