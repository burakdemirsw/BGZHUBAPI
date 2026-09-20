using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;

namespace Ai.Application.Services;

/// <summary>
/// AiRequestLog kayıtlarından Qwen fine-tune dataseti üretir ve opsiyonel trainer çalıştırır.
/// </summary>
public interface IAiRequestLogFineTuneService
{
    /// <summary>
    /// Başarılı AiRequestLog kayıtlarını JSONL eğitim datasına dönüştürür.
    /// </summary>
    Task<AiRequestLogFineTunePrepareResponse> PrepareQwenDatasetAsync(
        AiRequestLogFineTunePrepareRequest request,
        CancellationToken cancellationToken = default);
}
