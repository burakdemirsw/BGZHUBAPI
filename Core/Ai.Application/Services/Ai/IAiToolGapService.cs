using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiToolGap;
using Application.DTOs.Common;

namespace Ai.Application.Services
{
    /// <summary>
    /// Tool'ların yetersiz kaldığı durumların kaydı (AiToolGaps) ve tür kataloğu (AiToolGapReasons).
    /// </summary>
    public interface IAiToolGapService
    {
        /// <summary>
        /// AI chat akışından kayıt açar. Tür pasifse veya aynı kayıt varsa yazmaz; hata sohbeti bozmasın diye fırlatılmaz, loglanır.
        /// </summary>
        Task RecordAsync(RecordAiToolGapRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kayıtları filtreleyip en yeni önce sayfalı döner.
        /// </summary>
        Task<PagedResult<AiToolGapResponse>> GetPagedAsync(AiToolGapPagedRequest request);

        /// <summary>
        /// Kaydı id ile döner.
        /// </summary>
        Task<AiToolGapResponse> GetByIdAsync(Guid id);

        /// <summary>
        /// Kaydı çözüldü/açık olarak işaretler ve çözüm notunu günceller.
        /// </summary>
        Task UpdateAsync(Guid id, UpdateAiToolGapRequest request);

        /// <summary>
        /// Kaydı siler.
        /// </summary>
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Tür kataloğunu SortOrder sırasıyla döner.
        /// </summary>
        Task<List<AiToolGapReasonResponse>> GetReasonsAsync();

        /// <summary>
        /// Türün adını, açıklamasını, sırasını ve kaydedilip kaydedilmeyeceğini günceller.
        /// </summary>
        Task UpdateReasonAsync(Guid id, UpdateAiToolGapReasonRequest request);
    }
}
