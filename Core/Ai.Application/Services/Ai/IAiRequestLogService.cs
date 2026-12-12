using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;

namespace Ai.Application.Services
{
    public interface IAiRequestLogService
    {
        // CRUD
        // companyId verilirse yalnız o şirketin logları döner; boşsa bütün şirketler (yalnız Sistem Yöneticisi için).
        Task<PagedResult<AiRequestLogSummaryResponse>> GetPagedAsync(PaginationRequest request, Guid? companyId = null);
        Task<AiRequestLogResponse> GetByIdAsync(Guid id, Guid? companyId = null);
        Task<List<AiRequestLogSummaryResponse>> GetByCompanyIdAsync(Guid companyId, int limit = 100);
        Task<List<AiRequestLogSummaryResponse>> GetByConversationIdAsync(Guid conversationId, Guid? companyId = null);
        Task<List<AiRequestLogSummaryResponse>> GetFailedLogsAsync(Guid companyId, int limit = 100);
        Task<AiRequestLogResponse> CreateAsync(CreateAiRequestLogRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Maliyeti olup yerel para (LocalCurrencyCode, "TRY") karşılığı boş kalan logları (kur yokken yazılanlar, eski
        /// loglar) logun gününe ait TCMB bülteniyle doldurur; doldurulan log sayısını döner. Eksik bültenler en fazla
        /// maxFetches istekle çekilir.
        /// </summary>
        Task<int> FillMissingLocalCostsAsync(int maxRows, int maxFetches, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kaynağın kaydına (SourceRecordId, ör. site sohbeti) bugüne kadar yapılan AI harcaması, yerel para
        /// (LocalCurrencyCode, "TRY") ile. Kuru henüz işlenmemiş istekler en son kurla çevrilir; fiyatı tanımlı olmayan
        /// modelin istekleri toplama girmez.
        /// </summary>
        Task<decimal> GetRecordLocalCostAsync(Guid companyId, Guid sourceRecordId, CancellationToken cancellationToken = default);

        // Raporlar
        Task<AiUsageReportResponse> GetUsageReportAsync(AiReportFilterRequest filter);
        Task<AiErrorReportResponse> GetErrorReportAsync(AiReportFilterRequest filter);
        Task<AiCostReportResponse> GetCostReportAsync(AiReportFilterRequest filter);
    }
}
