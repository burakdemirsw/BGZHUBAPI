using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ImageSearch;

namespace Application.Services
{
    /// <summary>
    /// Qdrant ile vektör arama servisi.
    /// </summary>
    public interface IVectorSearchService
    {
        /// <summary>
        /// Benzer ürünleri cosine similarity ile arar.
        /// </summary>
        /// <param name="queryEmbedding">Sorgu vektörü.</param>
        /// <param name="topK">Maksimum sonuç sayısı.</param>
        /// <param name="minSimilarity">Minimum benzerlik skoru (0-1).</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Benzer ürün listesi.</returns>
        Task<IEnumerable<SimilarProductResponse>> SearchSimilarAsync(
            float[] queryEmbedding,
            int topK = 10,
            float minSimilarity = 0.7f,
            CancellationToken ct = default);

        /// <summary>
        /// Ürün embedding'ini Qdrant'a ekler.
        /// </summary>
        /// <param name="productId">Ürün ID.</param>
        /// <param name="embedding">Embedding vektörü.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Qdrant point ID.</returns>
        Task<Guid> UpsertEmbeddingAsync(Guid productId, float[] embedding, CancellationToken ct = default);

        /// <summary>
        /// Ürün embedding'ini Qdrant'tan siler.
        /// </summary>
        /// <param name="productId">Ürün ID.</param>
        /// <param name="ct">Cancellation token.</param>
        Task DeleteEmbeddingAsync(Guid productId, CancellationToken ct = default);

        /// <summary>
        /// Collection'ı oluşturur (yoksa).
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        Task EnsureCollectionExistsAsync(CancellationToken ct = default);

        /// <summary>
        /// Collection'daki toplam vektör sayısını döner.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        Task<ulong> GetVectorCountAsync(CancellationToken ct = default);

        /// <summary>
        /// Qdrant collection'ını silip yeniden oluşturur.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        Task DeleteCollectionAsync(CancellationToken ct = default);
    }
}
