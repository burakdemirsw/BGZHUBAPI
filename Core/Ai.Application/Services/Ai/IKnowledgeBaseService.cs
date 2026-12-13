using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.Services
{
    /// <summary>
    /// Ortak bilgi bankası (dbo.KnowledgeBaseEntries + dbo.KnowledgeBaseTypes): AI uygulamalarının bilgi ve talimatları.
    /// Ekran uçlarında şirket istek yapan kullanıcının şirketidir; kullanıcı kendi şirketinin kayıtlarını ve genel
    /// kayıtları görür. Genel kayıtları ve talimatları yalnız Sistem Yöneticisi değiştirir.
    /// </summary>
    public interface IKnowledgeBaseService
    {
        /// <summary>Uygulamanın seçilebilecek tipleri, koşulları, eklentileri ve kullanıcının Sistem Yöneticisi olup olmadığı.</summary>
        Task<KnowledgeBaseMetaResponse> GetMetaAsync(Guid userId, KnowledgeBaseAppRequest request, CancellationToken cancellationToken = default);

        /// <summary>Uygulamanın genel kayıtları ve kullanıcının şirketinin kayıtları (talimatlar önce, sıraya göre).</summary>
        Task<List<KnowledgeBaseEntryResponse>> GetEntriesAsync(Guid userId, KnowledgeBaseAppRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kullanıcının şirketinde AI'a verilen kayıtların toplam uzunluğu ve sınırı; sınırı olmayan uygulamada null.
        /// </summary>
        Task<KnowledgeBaseCapacityResponse?> GetCapacityAsync(Guid userId, KnowledgeBaseAppRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kayıt ekler.</summary>
        Task<KnowledgeBaseEntryResponse> CreateAsync(Guid userId, CreateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kaydı günceller.</summary>
        Task<KnowledgeBaseEntryResponse> UpdateAsync(Guid userId, UpdateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kaydı siler.</summary>
        Task DeleteAsync(Guid userId, KnowledgeBaseEntryIdRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// AI'a verilecek aktif kayıtlar: uygulamanın genel kayıtları ve şirketin kayıtları; eklentiye bağlı olanlar yalnız o
        /// eklentide. Pasif tipin kayıtları dönmez. Sıra: genel kayıtlar önce, sonra sıra numarası.
        /// </summary>
        Task<IReadOnlyList<KnowledgeBasePromptEntry>> GetPromptEntriesAsync(Guid companyId, string appCode, Guid? extensionId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Bilgi bankası değiştiğinde önbelleği geçersiz kılan sayaç (singleton): önbellek anahtarları sürümü taşır, kayıt
    /// değişince sürüm artar. Yalnız bu sunucuyu etkiler; diğer sunucular önbellek süresi dolunca yeni kayıtları görür.
    /// </summary>
    public interface IKnowledgeBaseCacheSignal
    {
        long Version { get; }

        void Changed();
    }
}
