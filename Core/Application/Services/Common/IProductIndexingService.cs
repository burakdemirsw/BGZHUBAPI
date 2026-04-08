using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ImageSearch;

namespace Application.Services
{
    /// <summary>
    /// Ürün indexleme (embedding üretimi + Qdrant kayıt) servisi.
    /// </summary>
    public interface IProductIndexingService
    {
        /// <summary>
        /// Tek ürünü indexler.
        /// </summary>
        /// <param name="productId">Ürün ID.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Başarılı mı?</returns>
        Task<bool> IndexProductAsync(Guid productId, CancellationToken ct = default);

        /// <summary>
        /// Toplu indexleme yapar.
        /// </summary>
        /// <param name="productIds">Ürün ID listesi.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Indexleme sonucu.</returns>
        Task<IndexingResultResponse> IndexBatchAsync(
            IEnumerable<Guid> productIds,
            CancellationToken ct = default);

        /// <summary>
        /// Tüm embedding'i olmayan ürünleri indexler.
        /// </summary>
        /// <param name="batchSize">Batch boyutu.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Indexleme sonucu.</returns>
        Task<IndexingResultResponse> IndexAllPendingAsync(
            int batchSize = 50,
            CancellationToken ct = default);

        /// <summary>
        /// Ürün embedding'ini siler.
        /// </summary>
        /// <param name="productId">Ürün ID.</param>
        /// <param name="ct">Cancellation token.</param>
        Task RemoveIndexAsync(Guid productId, CancellationToken ct = default);

        /// <summary>
        /// Feed'den sync + indexleme yapar (tam pipeline).
        /// Unique key: CompanyId + Barcode veya CompanyId + ItemIntegrationId
        /// </summary>
        /// <param name="feedUrl">Feed URL.</param>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Sync sonucu.</returns>
        Task<SyncFeedResponse> SyncAndIndexFeedAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default);

        /// <summary>
        /// Tüm ürünleri DB'den ve Qdrant'tan siler.
        /// </summary>
        /// <param name="companyId">Şirket ID.</param>
        /// <param name="integrationId">Entegrasyon ID (opsiyonel).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Silme sonucu.</returns>
        Task<PurgeAllProductsResponse> PurgeAllProductsAsync(
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default);
    }
}
