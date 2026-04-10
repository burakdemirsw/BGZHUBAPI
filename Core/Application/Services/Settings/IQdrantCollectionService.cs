using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.QdrantCollection;

namespace Application.Services.Settings
{
    /// <summary>
    /// Qdrant collection CRUD ve yaşam döngüsü yönetim servisi.
    /// Her şirket için ayrı collection oluşturur, siler ve izler.
    /// </summary>
    public interface IQdrantCollectionService
    {
        /// <summary>
        /// Şirket için belirtilen tipteki collection'ı getirir veya yoksa oluşturur.
        /// Qdrant'ta collection yaratılır ve DB'ye kaydedilir.
        /// </summary>
        Task<QdrantCollectionResponse> GetOrCreateCollectionAsync(
            Guid companyId,
            string collectionType,
            int embeddingDimension = 512,
            CancellationToken ct = default);

        /// <summary>
        /// Şirketin belirtilen tipteki collection adını döner.
        /// </summary>
        Task<string?> GetCollectionNameAsync(
            Guid companyId,
            string collectionType,
            CancellationToken ct = default);

        /// <summary>
        /// Şirkete ait tüm collection'ları listeler.
        /// </summary>
        Task<List<QdrantCollectionResponse>> GetByCompanyAsync(
            Guid companyId,
            CancellationToken ct = default);

        /// <summary>
        /// Şirkete ait belirtilen tipteki collection'ı Qdrant'tan ve DB'den siler.
        /// Kullanıcının verilerini temizlemek için kullanılır.
        /// </summary>
        Task DeleteCollectionAsync(
            Guid companyId,
            string collectionType,
            CancellationToken ct = default);

        /// <summary>
        /// Şirkete ait TÜM collection'ları Qdrant'tan ve DB'den siler.
        /// </summary>
        Task DeleteAllCollectionsAsync(
            Guid companyId,
            CancellationToken ct = default);

        /// <summary>
        /// Collection'ın point sayısını günceller (cache).
        /// </summary>
        Task UpdatePointCountAsync(
            Guid companyId,
            string collectionType,
            long pointCount,
            CancellationToken ct = default);
    }
}
