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
        string? instructions,
        List<OpenAiInputItem> input,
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
            Instructions = string.IsNullOrEmpty(instructions) ? null : instructions,
            Input = input,
            Tools = tools
        };

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        var json = JsonSerializer.Serialize(requestBody, jsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        _logger.LogInformation("OpenAI Responses API isteği gönderiliyor: {InputCount} item, Tools={HasTools}",
            input.Count, tools is not null);

        var stopwatch = Stopwatch.StartNew();
        var response = await client.PostAsync(OpenAiApiUrl, content);
        var responseJson = await response.Content.ReadAsStringAsync();
        stopwatch.Stop();

        if (!response.IsSuccessStatusCode)
        {
           // _logger.LogError("OpenAI hatası: {StatusCode} - {Response}", response.StatusCode, responseJson);

            await LogRequestAsync(logContext, json, responseJson, (int)response.StatusCode,
                isSuccess: false, errorMessage: $"OpenAI API hatası: {response.StatusCode}",
                model: DefaultModel, durationMs: stopwatch.ElapsedMilliseconds);

            return new OpenAiCallResult(false, null, $"OpenAI API hatası: {response.StatusCode}", null, null, null, null, null, null, null);
        }

        var openAiResponse = JsonSerializer.Deserialize<OpenAiResponseBody>(responseJson, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        });

        // Tool call'ları output[type=function_call] itemlarından al
        List<OpenAiToolCall>? toolCalls = null;
        var functionCallItems = openAiResponse?.Output?.Where(o => o.Type == "function_call").ToList();
        if (functionCallItems is { Count: > 0 })
        {
            toolCalls = functionCallItems.Select(fc => new OpenAiToolCall
            {
                Id = fc.CallId,  // call_id, function_call_output ile eşleşmek için kullanılır
                Type = "function_call",
                Function = new OpenAiFunctionCall
                {
                    Name = fc.Name,
                    Arguments = fc.Arguments
                }
            }).ToList();
        }

        // Yanıt metnini al — function_call varsa message'ı yoksay
        string? assistantMessage = null;
        if (toolCalls is null or { Count: 0 })
        {
            var messageItem = openAiResponse?.Output?.FirstOrDefault(o => o.Type == "message");
            var textContent = messageItem?.Content?.FirstOrDefault(c => c.Type == "output_text");
            assistantMessage = textContent?.Text;
        }

        var usage = openAiResponse?.Usage;
        decimal? costUsd = null;
        if (usage is not null)
        {
            var inputCost = (usage.InputTokens ?? 0) * 0.00000015m;
            var outputCost = (usage.OutputTokens ?? 0) * 0.0000006m;
            costUsd = inputCost + outputCost;
        }

        _logger.LogInformation("OpenAI Responses API yanıtı alındı: {InputTokens} input, {OutputTokens} output, ToolCalls={ToolCallCount}, Duration={DurationMs}ms",
            usage?.InputTokens, usage?.OutputTokens, toolCalls?.Count ?? 0, stopwatch.ElapsedMilliseconds);

        await LogRequestAsync(logContext, json, responseJson, (int)response.StatusCode,
            isSuccess: true, errorMessage: null,
            model: openAiResponse?.Model ?? DefaultModel, durationMs: stopwatch.ElapsedMilliseconds,
            inputTokens: usage?.InputTokens, outputTokens: usage?.OutputTokens,
            totalTokens: usage?.TotalTokens, costUsd: costUsd);

        return new OpenAiCallResult(
            true,
            assistantMessage,
            null,
            openAiResponse?.Model ?? DefaultModel,
            openAiResponse?.Id,
            usage?.InputTokens,
            usage?.OutputTokens,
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
    // INTERNAL MODELS (OpenAI Responses API request/response deserialization)
    // ══════════════════════════════════════════════════════════════════════════════

    private class OpenAiRequest
    {
        public string Model { get; set; } = DefaultModel;
        public string? Instructions { get; set; }
        public List<OpenAiInputItem> Input { get; set; } = [];
        public List<OpenAiTool>? Tools { get; set; }
    }

    private class OpenAiResponseBody
    {
        public string? Id { get; set; }
        public string? Model { get; set; }
        public List<OpenAiOutputItem>? Output { get; set; }
        public OpenAiUsage? Usage { get; set; }
    }

    private class OpenAiOutputItem
    {
        public string? Type { get; set; }   // "message" | "function_call"
        public string? Id { get; set; }
        public string? CallId { get; set; }
        public string? Name { get; set; }
        public string? Arguments { get; set; }
        public string? Role { get; set; }
        public List<OpenAiOutputContent>? Content { get; set; }
    }

    private class OpenAiOutputContent
    {
        public string? Type { get; set; }   // "output_text"
        public string? Text { get; set; }
    }

    private class OpenAiUsage
    {
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public int? TotalTokens { get; set; }
    }
}
