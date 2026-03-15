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
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Parse edilen ürün listesi.</returns>
        Task<IEnumerable<XmlProductDto>> ParseFeedAsync(string feedUrl, CancellationToken ct = default);

        /// <summary>
        /// Delta tespiti - yeni veya değişen ürünleri bulur.
        /// </summary>
        /// <param name="feedUrl">Feed URL'i.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Yeni/değişen ürün listesi.</returns>
        Task<IEnumerable<XmlProductDto>> GetChangedProductsAsync(
            string feedUrl,
            Guid? integrationId = null,
            CancellationToken ct = default);

        /// <summary>
        /// Feed'i senkronize eder ve DB'ye kaydeder.
        /// </summary>
        /// <param name="feedUrl">Feed URL'i.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Sync sonucu.</returns>
        Task<SyncFeedResponse> SyncFeedAsync(
            string feedUrl,
            Guid? integrationId = null,
            CancellationToken ct = default);
    }
}
