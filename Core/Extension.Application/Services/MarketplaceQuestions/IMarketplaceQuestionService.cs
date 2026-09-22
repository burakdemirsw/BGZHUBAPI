using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>Kaydedilmiş pazaryeri sorularının okunması.</summary>
public interface IMarketplaceQuestionService
{
    /// <summary>
    /// Şirketin soru aktarılan pazaryerlerini (senkron durumu açılmış ya da sorusu olan) açık/toplam soru sayılarıyla döner.
    /// </summary>
    Task<MarketplaceQuestionPlatformSummaryResponse> GetPlatformsAsync(Guid companyId, CancellationToken cancellationToken = default);

    Task<PagedResult<MarketplaceQuestionListItemResponse>> GetPagedAsync(MarketplaceQuestionListRequest request, CancellationToken cancellationToken = default);

    Task<MarketplaceQuestionDetailResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Aktif normalize durumlar (liste filtresi için).</summary>
    Task<List<MarketplaceQuestionStatusResponse>> GetStatusesAsync(CancellationToken cancellationToken = default);
}
