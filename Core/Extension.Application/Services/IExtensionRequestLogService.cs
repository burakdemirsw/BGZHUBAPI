using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Application.DTOs.ExtensionRequestLog;

namespace Extension.Application.Services
{
    /// <summary>
    /// Extension (pazaryeri, website, kargo, Nebim) dış API çağrı logları (ExtensionRequestLogs) ve kullanım raporu.
    /// </summary>
    public interface IExtensionRequestLogService
    {
        /// <summary>
        /// Logları filtreleyip en yeni önce sayfalı döner (request/response JSON'suz özet).
        /// </summary>
        Task<PagedResult<ExtensionRequestLogSummaryResponse>> GetPagedAsync(ExtensionRequestLogPagedRequest request);

        /// <summary>
        /// Logu request/response JSON'u ile döner.
        /// </summary>
        Task<ExtensionRequestLogResponse> GetByIdAsync(Guid id);

        /// <summary>
        /// Konuşmaya ait logları en yeni önce döner.
        /// </summary>
        Task<List<ExtensionRequestLogSummaryResponse>> GetByConversationIdAsync(Guid conversationId);

        /// <summary>
        /// Şirketin başarısız son loglarını döner.
        /// </summary>
        Task<List<ExtensionRequestLogSummaryResponse>> GetFailedLogsAsync(Guid companyId, int limit = 100);

        /// <summary>
        /// Logu siler.
        /// </summary>
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Çağrı sayısı, hata oranı ve ortalama süreyi sağlayıcı, tool ve gün kırılımında döner.
        /// </summary>
        Task<ExtensionUsageReportResponse> GetUsageReportAsync(ExtensionReportFilterRequest filter);
    }
}
