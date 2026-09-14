using System.Threading;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Nebim custom query için LLM sağlayıcısından yalnızca plan JSON çıktısı üretir.
/// </summary>
public interface ILlmPlannerClient
{
    /// <summary>
    /// Kullanıcı mesajı ve planner talimatlarından tek bir plan JSON nesnesi üretir.
    /// </summary>
    Task<LlmPlannerResult> GeneratePlanJsonAsync(
        string userMessage,
        string plannerInstructions,
        AiRequestLogContext? logContext = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Provider bağımsız planner çağrı sonucu.
/// </summary>
public sealed record LlmPlannerResult(
    bool Success,
    string? PlanJson,
    string? Error,
    string Provider,
    string? Model,
    bool UsedFallback,
    string? FallbackFromProvider);
