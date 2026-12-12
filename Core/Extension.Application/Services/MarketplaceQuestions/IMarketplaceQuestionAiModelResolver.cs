using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>Soru-cevap AI'ının kullanacağı modeli pazaryerinin ortak eşleştirmesinden çözer (taslak ve bilgi kaynağı önerisi ortak).</summary>
public interface IMarketplaceQuestionAiModelResolver
{
    /// <summary>
    /// Pazaryerinin (<paramref name="companyExtensionId"/>; verilmezse şirketin modeli eşleştirilmiş ilk aktif pazaryeri)
    /// eşleştirmesindeki model. Model seçiliyse yalnız o model; yalnız sağlayıcı seçiliyse sağlayıcının modelleri öncelik
    /// sırasıyla. Eşleştirme yoksa uygulamanın AI Ayarları'ndaki model (IAiAppModelService). Eşleştirmenin modeli aktif
    /// değilse ya da hiç kullanılabilir model yoksa MPQUESTION_010 fırlatır (AI kullanılamaz).
    /// </summary>
    Task<MarketplaceQuestionAiModelSelection> ResolveAsync(Guid companyId, Guid? companyExtensionId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Açıkça seçilen sağlayıcı / modeli çözer (Test Alanı'nda ayarı değiştirmeden denemek için). Model boşsa sağlayıcının
    /// modelleri öncelik sırasıyla. Sağlayıcı ya da model aktif değilse MPQUESTION_010 fırlatır.
    /// </summary>
    Task<MarketplaceQuestionAiModelSelection> ResolveExplicitAsync(Guid providerId, Guid? modelId, CancellationToken cancellationToken = default);
}
