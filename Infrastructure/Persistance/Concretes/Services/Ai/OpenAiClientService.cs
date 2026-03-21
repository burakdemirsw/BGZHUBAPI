using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Application.Services;
using Application.DTOs.AiRequestLog;

namespace Persistance.Concretes.Services;

/// <summary>
/// OpenAI Chat Completions API istemci servisi.
/// </summary>
public class OpenAiClientService : IOpenAiClientService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAiRequestLogService _aiRequestLogService;
    private readonly ILogger<OpenAiClientService> _logger;

    private const string OpenAiApiUrl = "https://api.openai.com/v1/responses";
    private const string DefaultModel = "gpt-4.1-mini";

    public OpenAiClientService(
        IHttpClientFactory httpClientFactory,
        IAiRequestLogService aiRequestLogService,
        ILogger<OpenAiClientService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _aiRequestLogService = aiRequestLogService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<OpenAiCallResult> SendChatCompletionAsync(
        string apiKey,
        List<OpenAiChatMessage> messages,
        decimal? temperature = null,
        decimal? topP = null,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null)
    {
        using var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        client.Timeout = TimeSpan.FromSeconds(60);

        var requestBody = new OpenAiRequest
        {
            Model = DefaultModel,
            Messages = messages,
            Temperature = temperature ?? 0.7m,
            TopP = topP ?? 1.0m,
            Tools = tools
        };

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        var json = JsonSerializer.Serialize(requestBody, jsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        _logger.LogInformation("OpenAI isteği gönderiliyor: {MessageCount} mesaj, Tools={HasTools}",
            messages.Count, tools is not null);

        var stopwatch = Stopwatch.StartNew();
        var response = await client.PostAsync(OpenAiApiUrl, content);
        var responseJson = await response.Content.ReadAsStringAsync();
        stopwatch.Stop();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("OpenAI hatası: {StatusCode} - {Response}", response.StatusCode, responseJson);

            await LogRequestAsync(logContext, json, responseJson, (int)response.StatusCode,
                isSuccess: false, errorMessage: $"OpenAI API hatası: {response.StatusCode}",
                model: DefaultModel, durationMs: stopwatch.ElapsedMilliseconds);

            return new OpenAiCallResult(false, null, $"OpenAI API hatası: {response.StatusCode}", null, null, null, null, null, null, null);
        }

        var openAiResponse = JsonSerializer.Deserialize<OpenAiResponse>(responseJson, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        });

        var choice = openAiResponse?.Choices?.FirstOrDefault();
        var assistantMessage = choice?.Message?.Content;
        var toolCalls = choice?.Message?.ToolCalls;
        var finishReason = choice?.FinishReason;
        var usage = openAiResponse?.Usage;

        // Token maliyeti hesapla (gpt-4o-mini fiyatları)
        decimal? costUsd = null;
        if (usage is not null)
        {
            var inputCost = (usage.PromptTokens ?? 0) * 0.00000015m;
            var outputCost = (usage.CompletionTokens ?? 0) * 0.0000006m;
            costUsd = inputCost + outputCost;
        }

        _logger.LogInformation("OpenAI yanıtı alındı: {InputTokens} input, {OutputTokens} output, FinishReason={FinishReason}, Duration={DurationMs}ms",
            usage?.PromptTokens, usage?.CompletionTokens, finishReason, stopwatch.ElapsedMilliseconds);

        await LogRequestAsync(logContext, json, responseJson, (int)response.StatusCode,
            isSuccess: true, errorMessage: null,
            model: openAiResponse?.Model ?? DefaultModel, durationMs: stopwatch.ElapsedMilliseconds,
            inputTokens: usage?.PromptTokens, outputTokens: usage?.CompletionTokens,
            totalTokens: usage?.TotalTokens, costUsd: costUsd);

        return new OpenAiCallResult(
            true,
            assistantMessage,
            null,
            openAiResponse?.Model ?? DefaultModel,
            openAiResponse?.Id,
            usage?.PromptTokens,
            usage?.CompletionTokens,
            usage?.TotalTokens,
            costUsd,
            toolCalls
        );
    }

    private async Task LogRequestAsync(
        AiRequestLogContext? logContext,
        string? requestBody,
        string? responseBody,
        int? statusCode,
        bool isSuccess,
        string? errorMessage,
        string? model,
        long? durationMs,
        int? inputTokens = null,
        int? outputTokens = null,
        int? totalTokens = null,
        decimal? costUsd = null)
    {
        if (logContext is null) return;

        try
        {
            await _aiRequestLogService.CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: logContext.CompanyId,
                UserId: logContext.UserId,
                ConversationId: logContext.ConversationId,
                AssistantId: logContext.AssistantId,
                Endpoint: OpenAiApiUrl,
                Model: model,
                RequestBody: requestBody,
                ResponseBody: responseBody,
                StatusCode: statusCode,
                IsSuccess: isSuccess,
                ErrorMessage: errorMessage,
                InputTokens: inputTokens,
                OutputTokens: outputTokens,
                TotalTokens: totalTokens,
                CostUsd: costUsd,
                DurationMs: durationMs));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI request log kaydedilemedi: {Error}", ex.Message);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // INTERNAL MODELS (OpenAI request/response deserialization)
    // ══════════════════════════════════════════════════════════════════════════════

    private class OpenAiRequest
    {
        public string Model { get; set; } = DefaultModel;
        public List<OpenAiChatMessage> Messages { get; set; } = [];
        public decimal Temperature { get; set; } = 0.7m;
        public decimal TopP { get; set; } = 1.0m;
        public List<OpenAiTool>? Tools { get; set; }
    }

    private class OpenAiResponse
    {
        public string? Id { get; set; }
        public string? Model { get; set; }
        public List<OpenAiChoice>? Choices { get; set; }
        public OpenAiUsage? Usage { get; set; }
    }

    private class OpenAiChoice
    {
        public int Index { get; set; }
        public OpenAiMessageResponse? Message { get; set; }
        public string? FinishReason { get; set; }
    }

    private class OpenAiMessageResponse
    {
        public string? Role { get; set; }
        public string? Content { get; set; }
        public List<OpenAiToolCall>? ToolCalls { get; set; }
    }

    private class OpenAiUsage
    {
        public int? PromptTokens { get; set; }
        public int? CompletionTokens { get; set; }
        public int? TotalTokens { get; set; }
    }
}
