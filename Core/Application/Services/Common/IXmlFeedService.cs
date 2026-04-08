using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ImageSearch;

namespace Application.Services
{
    /// <summary>
    /// XML feed parse ve delta tespiti servisi.
    /// </summary>
    public interface IXmlFeedService
    {
        /// <summary>
        /// XML feed'den ürünleri parse eder.
        /// </summary>
        /// <param name="feedUrl">Feed URL'i.</param>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Parse edilen ürün listesi.</returns>
        Task<IEnumerable<XmlProductDto>> ParseFeedAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default);

        /// <summary>
        /// Delta tespiti - yeni veya değişen ürünleri bulur.
        /// </summary>
        /// <param name="feedUrl">Feed URL'i.</param>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Yeni/değişen ürün listesi.</returns>
        Task<IEnumerable<XmlProductDto>> GetChangedProductsAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default);

        /// <summary>
        /// Feed'i senkronize eder ve DB'ye kaydeder.
        /// Unique key: CompanyId + Barcode veya CompanyId + ItemIntegrationId
        /// </summary>
        /// <param name="feedUrl">Feed URL'i.</param>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Sync sonucu.</returns>
        Task<SyncFeedResponse> SyncFeedAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default);

        /// <summary>
        /// Feed ile sistemdeki verileri karşılaştırarak senkronizasyon sağlık durumunu döner.
        /// </summary>
        /// <param name="feedUrl">Feed URL'i.</param>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Senkronizasyon sağlık durumu.</returns>
        Task<FeedSyncHealthResponse> GetFeedSyncHealthAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default);

        /// <summary>
        /// Belirli bir feed URL'i için cache'i temizler.
        /// </summary>
        /// <param name="feedUrl">Feed URL'i.</param>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        void InvalidateFeedCache(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null);
    }
}
