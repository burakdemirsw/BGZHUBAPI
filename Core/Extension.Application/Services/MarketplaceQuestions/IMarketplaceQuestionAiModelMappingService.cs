using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Pazaryeri başına Soru &amp; Cevap AI modeli (tüm şirketler için ortak). Yalnız Sistem Yöneticisi okur ve değiştirir
/// (controller'da <c>[SystemAdminRequired]</c>). Eşleştirmesi olmayan pazaryerinde AI kullanılamaz.
/// </summary>
public interface IMarketplaceQuestionAiModelMappingService
{
    /// <summary>Soru aktarımı desteklenen tüm pazaryerleri ve eşleştirilen modelleri.</summary>
    Task<List<MarketplaceQuestionAiModelMappingResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Pazaryerinin modelini kaydeder; sağlayıcı boşsa eşleştirmeyi kaldırır. Sağlayıcı aktif olmalı, model verildiyse o
    /// sağlayıcının aktif modeli olmalıdır.
    /// </summary>
    Task<MarketplaceQuestionAiModelMappingResponse> SaveAsync(SaveMarketplaceQuestionAiModelMappingRequest request, CancellationToken cancellationToken = default);
}
