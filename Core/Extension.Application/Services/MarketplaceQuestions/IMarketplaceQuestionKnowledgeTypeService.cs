using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap bilgi kaynağı tipleri: tüm şirketler için ortak liste. Herkes okur (Bilgi Kaynakları'nda tip seçimi);
/// ekleme, değiştirme ve silme yalnız Sistem Yöneticisi (AUTH_007).
/// </summary>
public interface IMarketplaceQuestionKnowledgeTypeService
{
    /// <summary>Tüm tipler (pasifler dahil) sırasıyla; kayıt sayısı yalnız Sistem Yöneticisi'ne dolu.</summary>
    Task<List<MarketplaceQuestionKnowledgeTypeResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Tip ekler; ad benzersiz olmalıdır.</summary>
    Task<MarketplaceQuestionKnowledgeTypeResponse> CreateAsync(Guid userId, CreateMarketplaceQuestionKnowledgeTypeRequest request, CancellationToken cancellationToken = default);

    /// <summary>Tipi günceller; sistem tipinin ya da kaydı olan tipin kullanımı değişmez, sistem tipi pasif yapılamaz.</summary>
    Task<MarketplaceQuestionKnowledgeTypeResponse> UpdateAsync(Guid userId, UpdateMarketplaceQuestionKnowledgeTypeRequest request, CancellationToken cancellationToken = default);

    /// <summary>Tipi siler; sistem tipi ve kaydı olan tip silinmez.</summary>
    Task DeleteAsync(Guid userId, MarketplaceQuestionKnowledgeTypeIdRequest request, CancellationToken cancellationToken = default);
}
