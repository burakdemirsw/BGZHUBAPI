using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Pazaryeri sorularını şirket + pazaryeri bazında çeker ve dbo.MarketplaceQuestions / Answers tablolarına yazar.
/// Takip dbo.MarketplaceQuestionSyncStates'tedir.
/// </summary>
public interface IMarketplaceQuestionSyncService
{
    /// <summary>Tek şirketin (isteğe bağlı tek pazaryerinin) sorularını hemen çeker.</summary>
    Task<List<MarketplaceQuestionSyncResult>> SyncCompanyAsync(MarketplaceQuestionSyncRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Soru aktarımı desteklenen, aktif sağlayıcıları listeler. Şirket verilirse şirketin extension kaydı ve aktifliği de döner.
    /// </summary>
    Task<List<MarketplaceQuestionProviderResponse>> GetProvidersAsync(Guid? companyId = null, CancellationToken cancellationToken = default);

    /// <summary>Senkron durumu henüz açılmamış şirket + pazaryerleri için satır açar (arka plan turunun başında).</summary>
    Task EnsureSyncStatesAsync(CancellationToken cancellationToken = default);

    /// <summary>Zamanı gelmiş, açık ve kilitsiz hedeflerin Id'lerini döner.</summary>
    Task<List<Guid>> GetDueSyncStateIdsAsync(int maxCount, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hedefi kilitleyip tarar. Başka bir örnek kilitlediyse null döner. Tarih verilirse o pencere taranır ve
    /// kaldığı yer değişmez; verilmezse kaldığı yerden devam edilir.
    /// </summary>
    Task<MarketplaceQuestionSyncResult?> SyncStateAsync(Guid syncStateId, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);

    Task<PagedResult<MarketplaceQuestionSyncStateResponse>> GetSyncStatesPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default);

    Task UpdateSyncStateAsync(Guid companyExtensionId, UpdateMarketplaceQuestionSyncStateRequest request, CancellationToken cancellationToken = default);
}
