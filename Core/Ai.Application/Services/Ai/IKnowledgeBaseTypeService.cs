using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.Services
{
    /// <summary>
    /// Ortak bilgi bankası tipleri (dbo.KnowledgeBaseTypes): tüm şirketler için ortak liste. Bir uygulamanın ekranı o uygulamanın
    /// tiplerini ve bütün uygulamalarda geçen (ortak) tipleri görür. Herkes okur; ekleme, değiştirme ve silme yalnız Sistem
    /// Yöneticisi. Sistem tipleri (Bilgi, Talimat) silinmez, kullanımı değişmez, pasif yapılamaz; kaydı olan tipin
    /// kullanımı değişmez ve silinmez. Pasif tipin kayıtları AI'a verilmez.
    /// </summary>
    public interface IKnowledgeBaseTypeService
    {
        /// <summary>
        /// Uygulamada geçen tipler (pasifler dahil) sırasıyla; uygulama verilmezse bütün uygulamaların tipleri. Kayıt sayısı
        /// yalnız Sistem Yöneticisi'ne dolu.
        /// </summary>
        Task<List<KnowledgeBaseTypeDetailResponse>> GetTypesAsync(Guid userId, KnowledgeBaseTypeListRequest request, CancellationToken cancellationToken = default);

        /// <summary>Tip ekler; ad, tipin geçtiği uygulamalarda benzersiz olmalıdır.</summary>
        Task<KnowledgeBaseTypeDetailResponse> CreateAsync(Guid userId, CreateKnowledgeBaseTypeRequest request, CancellationToken cancellationToken = default);

        /// <summary>Tipi günceller.</summary>
        Task<KnowledgeBaseTypeDetailResponse> UpdateAsync(Guid userId, UpdateKnowledgeBaseTypeRequest request, CancellationToken cancellationToken = default);

        /// <summary>Tipi siler.</summary>
        Task DeleteAsync(Guid userId, KnowledgeBaseTypeIdRequest request, CancellationToken cancellationToken = default);
    }
}
