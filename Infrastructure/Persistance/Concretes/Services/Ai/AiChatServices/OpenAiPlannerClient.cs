using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Planner arayüzünü mevcut OpenAI istemcisine adapte eder.
/// </summary>
public sealed class OpenAiPlannerClient : ILlmPlannerClient
{
    private readonly IOpenAiClientService _openAiClientService;
    private readonly ILogger<OpenAiPlannerClient> _logger;

    public OpenAiPlannerClient(
        IOpenAiClientService openAiClientService,
        ILogger<OpenAiPlannerClient> logger)
    {
        ArgumentNullException.ThrowIfNull(openAiClientService);
        ArgumentNullException.ThrowIfNull(logger);

        _openAiClientService = openAiClientService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<LlmPlannerResult> GeneratePlanJsonAsync(
        string userMessage,
        string plannerInstructions,
        AiRequestLogContext? logContext = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userMessage))
            return new LlmPlannerResult(false, null, "Kullanıcı mesajı boş.", "openai", null, false, null);

        if (string.IsNullOrWhiteSpace(plannerInstructions))
            return new LlmPlannerResult(false, null, "Planner talimatı boş.", "openai", null, false, null);

        var enrichedLogContext = logContext with { Provider = "openai" };

        var input = new List<OpenAiInputItem>
        {
            new()
            {
                Role = "user",
                Content = userMessage
            }
        };

        var result = await _openAiClientService
            .SendChatCompletionAsync(plannerInstructions, input, null, enrichedLogContext)
            .ConfigureAwait(false);

        if (!result.Success || string.IsNullOrWhiteSpace(result.Response))
        {
            var error = string.IsNullOrWhiteSpace(result.Error)
                ? "OpenAI planner yanıtı alınamadı."
                : result.Error;

            return new LlmPlannerResult(false, null, error, "openai", result.Model, false, null);
        }

        var planJson = LlmPlannerJsonExtractor.ExtractSinglePlanJson(result.Response);
        if (string.IsNullOrWhiteSpace(planJson))
        {
            _logger.LogWarning("OpenAI planner yanıtından plan JSON ayrıştırılamadı.");
            return new LlmPlannerResult(false, null, "OpenAI planner çıktısı plan formatında değil.", "openai", result.Model, false, null);
        }

        return new LlmPlannerResult(true, planJson, null, "openai", result.Model, false, null);
    }
}
