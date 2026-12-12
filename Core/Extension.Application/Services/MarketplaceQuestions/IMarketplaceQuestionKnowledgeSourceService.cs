using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap AI'ının bilgi kaynakları. Ekrandan yapılan işlemler istek yapan kullanıcının şirketiyle sınırlıdır.
/// </summary>
public interface IMarketplaceQuestionKnowledgeSourceService
{
    /// <summary>
    /// Kullanıcının şirketinin tüm bilgi kaynakları: önce AI talimatı bölümleri (sırasıyla), sonra bilgiler. Şirketin hiç
    /// talimat kaydı yoksa varsayılan talimat bölümleri eklenir.
    /// </summary>
    Task<List<MarketplaceQuestionKnowledgeSourceResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Soru &amp; Cevap ekranlarındaki yetki (Sistem Yöneticisi mi).</summary>
    Task<MarketplaceQuestionAccessResponse> GetAccessAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Bilgi kaynağı ekler; talimat bölümü yalnız Sistem Yöneticisi (AUTH_007).</summary>
    Task<MarketplaceQuestionKnowledgeSourceResponse> CreateAsync(Guid userId, CreateMarketplaceQuestionKnowledgeSourceRequest request, CancellationToken cancellationToken = default);

    /// <summary>Bilgi kaynağını günceller; aktif edilen AI önerisi onaylanmış sayılır. Talimat bölümü yalnız Sistem Yöneticisi.</summary>
    Task<MarketplaceQuestionKnowledgeSourceResponse> UpdateAsync(Guid userId, UpdateMarketplaceQuestionKnowledgeSourceRequest request, CancellationToken cancellationToken = default);

    /// <summary>Bilgi kaynağını siler; talimat bölümü yalnız Sistem Yöneticisi.</summary>
    Task DeleteAsync(Guid userId, MarketplaceQuestionKnowledgeSourceIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Şirketin cevaplanmış sorularını ve mevcut bilgileri AI'a inceletir; var olanlarda olmayan mağaza bilgilerini
    /// pasif öneri olarak ekler (kullanıcı kontrol edip aktif eder).
    /// </summary>
    Task<GenerateMarketplaceQuestionKnowledgeResponse> GenerateAsync(Guid userId, GenerateMarketplaceQuestionKnowledgeRequest request, CancellationToken cancellationToken = default);

    /// <summary>Taslak için aktif bilgiler (bilgi kullanımlı aktif tiplerden): genel olanlar ve verilen ürüne özel olanlar, "Başlık: içerik" biçiminde.</summary>
    Task<IReadOnlyList<string>> GetActiveForPromptAsync(Guid companyId, string? productCode, CancellationToken cancellationToken = default);

    /// <summary>Şirketin aktif AI talimatı bölümleri, sırasıyla; boşsa koddaki varsayılan talimat kullanılır.</summary>
    Task<IReadOnlyList<MarketplaceQuestionInstructionSection>> GetActiveInstructionsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Aktif platform politikaları (genel kayıtlar, bütün şirketler), sırasıyla; talimatın en başına konur.</summary>
    Task<IReadOnlyList<MarketplaceQuestionInstructionSection>> GetActivePoliciesAsync(CancellationToken cancellationToken = default);
}
