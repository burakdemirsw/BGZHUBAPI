using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;

namespace Ai.Application.Services
{
    public interface IAiRequestLogService
    {
        // CRUD
        Task<PagedResult<AiRequestLogSummaryResponse>> GetPagedAsync(PaginationRequest request);
        Task<AiRequestLogResponse> GetByIdAsync(Guid id);
        Task<List<AiRequestLogSummaryResponse>> GetByCompanyIdAsync(Guid companyId, int limit = 100);
        Task<List<AiRequestLogSummaryResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<List<AiRequestLogSummaryResponse>> GetFailedLogsAsync(Guid companyId, int limit = 100);
        Task<AiRequestLogResponse> CreateAsync(CreateAiRequestLogRequest request);
        Task DeleteAsync(Guid id);

        // Raporlar
        Task<AiUsageReportResponse> GetUsageReportAsync(AiReportFilterRequest filter);
        Task<AiErrorReportResponse> GetErrorReportAsync(AiReportFilterRequest filter);
        Task<AiCostReportResponse> GetCostReportAsync(AiReportFilterRequest filter);
    }
}
