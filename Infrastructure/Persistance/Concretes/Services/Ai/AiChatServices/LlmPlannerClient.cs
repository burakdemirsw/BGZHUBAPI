using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Konfigürasyona göre planner provider seçimini ve fallback akışını yönetir.
/// </summary>
public sealed class LlmPlannerClient : ILlmPlannerClient
{
    private readonly OpenAiPlannerClient _openAiPlannerClient;
    private readonly SqlCoderPlannerClient _sqlCoderPlannerClient;
    private readonly IOptions<LlmPlannerOptions> _options;
    private readonly ILogger<LlmPlannerClient> _logger;

    public LlmPlannerClient(
        OpenAiPlannerClient openAiPlannerClient,
        SqlCoderPlannerClient sqlCoderPlannerClient,
        IOptions<LlmPlannerOptions> options,
        ILogger<LlmPlannerClient> logger)
    {
        ArgumentNullException.ThrowIfNull(openAiPlannerClient);
        ArgumentNullException.ThrowIfNull(sqlCoderPlannerClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _openAiPlannerClient = openAiPlannerClient;
        _sqlCoderPlannerClient = sqlCoderPlannerClient;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<LlmPlannerResult> GeneratePlanJsonAsync(
        string userMessage,
        string plannerInstructions,
        AiRequestLogContext? logContext = null,
        CancellationToken cancellationToken = default)
    {
        var hasProviderOverride = !string.IsNullOrWhiteSpace(logContext?.Provider);
        var provider = hasProviderOverride
            ? NormalizeProvider(logContext?.Provider)
            : NormalizeProvider(_options.Value.Provider);

        if (string.Equals(provider, "sqlcoder", StringComparison.OrdinalIgnoreCase))
        {
            var sqlCoderResult = await _sqlCoderPlannerClient
                .GeneratePlanJsonAsync(userMessage, plannerInstructions, logContext with { Provider = "sqlcoder" }, cancellationToken)
                .ConfigureAwait(false);

            if (sqlCoderResult.Success)
                return sqlCoderResult;

            if (hasProviderOverride)
                return sqlCoderResult;

            if (!_options.Value.EnableFallbackToOpenAi)
                return sqlCoderResult;

            _logger.LogWarning("SQLCoder planner başarısız oldu, OpenAI fallback deneniyor. Error={Error}", sqlCoderResult.Error);

            var fallbackContext = logContext with
            {
                Provider = "openai",
                IsFallbackAttempt = true,
                FallbackFromProvider = "sqlcoder"
            };

            var openAiFallback = await _openAiPlannerClient
                .GeneratePlanJsonAsync(userMessage, plannerInstructions, fallbackContext, cancellationToken)
                .ConfigureAwait(false);

            if (!openAiFallback.Success)
                return openAiFallback with { UsedFallback = true, FallbackFromProvider = "sqlcoder" };

            return openAiFallback with { UsedFallback = true, FallbackFromProvider = "sqlcoder" };
        }

        return await _openAiPlannerClient
            .GeneratePlanJsonAsync(userMessage, plannerInstructions, logContext with { Provider = "openai" }, cancellationToken)
            .ConfigureAwait(false);
    }

    private static string NormalizeProvider(string? provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
            return "openai";

        return provider.Trim().ToLowerInvariant();
    }
}
