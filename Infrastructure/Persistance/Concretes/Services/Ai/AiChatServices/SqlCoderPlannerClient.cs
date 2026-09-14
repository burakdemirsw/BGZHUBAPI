using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Local LLM backend (Ollama / qwen2.5) üzerinden planner JSON üreten adapter.
/// </summary>
public sealed class SqlCoderPlannerClient : ILlmPlannerClient
{
    private const string InvalidJsonRetryInstruction = "Önceki çıktı geçersizdi. Yalnızca tek bir JSON nesnesi döndür. Cevap '{' ile başlamalı ve '}' ile bitmeli; markdown, açıklama veya düz metin yazma.";
    private const double PlannerTemperature = 0d;
    private const double PlannerTopP = 0.1d;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAiRequestLogService _aiRequestLogService;
    private readonly IOptions<LlmPlannerOptions> _options;
    private readonly ILogger<SqlCoderPlannerClient> _logger;

    public SqlCoderPlannerClient(
        IHttpClientFactory httpClientFactory,
        IAiRequestLogService aiRequestLogService,
        IOptions<LlmPlannerOptions> options,
        ILogger<SqlCoderPlannerClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(aiRequestLogService);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClientFactory = httpClientFactory;
        _aiRequestLogService = aiRequestLogService;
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
        if (string.IsNullOrWhiteSpace(userMessage))
            return new LlmPlannerResult(false, null, "Kullanıcı mesajı boş.", "sqlcoder", null, false, null);

        if (string.IsNullOrWhiteSpace(plannerInstructions))
            return new LlmPlannerResult(false, null, "Planner talimatı boş.", "sqlcoder", null, false, null);

        var config = _options.Value.SqlCoder;
        if (string.IsNullOrWhiteSpace(config.Endpoint))
            return new LlmPlannerResult(false, null, "SQLCoder endpoint ayarı eksik.", "sqlcoder", config.Model, false, null);

        if (!Uri.TryCreate(config.Endpoint, UriKind.Absolute, out _))
            return new LlmPlannerResult(false, null, "SQLCoder endpoint ayarı geçerli bir URL değil.", "sqlcoder", config.Model, false, null);

        var timeoutSeconds = Math.Clamp(config.TimeoutSeconds, 5, 180);
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        _logger.LogInformation("SQLCoder planner çağrısı başlatıldı. Model={Model}, Endpoint={Endpoint}", config.Model, config.Endpoint);

        var firstPrompt = BuildSinglePlannerPrompt(plannerInstructions, userMessage);
        var firstAttempt = await SendPlannerRequestAsync(
            client,
            config,
            plannerInstructions,
            userMessage,
            firstPrompt,
            cancellationToken).ConfigureAwait(false);

        if (!firstAttempt.Success)
        {
            await LogRequestAsync(logContext with { Provider = "sqlcoder" }, firstAttempt.RequestJson, firstAttempt.ResponseBody, firstAttempt.StatusCode, false,
                firstAttempt.ErrorMessage, config.Model, firstAttempt.DurationMs, config.Endpoint)
                .ConfigureAwait(false);

            return new LlmPlannerResult(false, null, firstAttempt.UserMessage, "sqlcoder", config.Model, false, null);
        }

        var planJson = TryExtractPlanJson(firstAttempt.ResponseBody);
        if (string.IsNullOrWhiteSpace(planJson))
        {
            var retryPrompt = BuildSinglePlannerPrompt(
                plannerInstructions,
                userMessage,
                InvalidJsonRetryInstruction);

            var retryAttempt = await SendPlannerRequestAsync(
                client,
                config,
                plannerInstructions,
                userMessage,
                retryPrompt,
                cancellationToken).ConfigureAwait(false);

            if (!retryAttempt.Success)
            {
                await LogRequestAsync(logContext with { Provider = "sqlcoder" }, retryAttempt.RequestJson, retryAttempt.ResponseBody, retryAttempt.StatusCode, false,
                    retryAttempt.ErrorMessage, config.Model, retryAttempt.DurationMs, config.Endpoint)
                    .ConfigureAwait(false);

                return new LlmPlannerResult(false, null, retryAttempt.UserMessage, "sqlcoder", config.Model, false, null);
            }

            planJson = TryExtractPlanJson(retryAttempt.ResponseBody);
            if (string.IsNullOrWhiteSpace(planJson))
            {
                // Ayrıştırma neden başarısız oldu görmek için modelin ham çıktısı gerekli.
                _logger.LogWarning(
                    "SQLCoder planner çıktısı ayrıştırılamadı. Model={Model}, RawResponse={RawResponse}",
                    config.Model,
                    retryAttempt.ResponseBody);

                await LogRequestAsync(logContext with { Provider = "sqlcoder" }, retryAttempt.RequestJson, retryAttempt.ResponseBody, retryAttempt.StatusCode, false,
                    "SQLCoder planner çıktısından plan JSON ayrıştırılamadı.", config.Model, retryAttempt.DurationMs, config.Endpoint)
                    .ConfigureAwait(false);

                return new LlmPlannerResult(false, null, "SQLCoder planner çıktısı plan formatında değil.", "sqlcoder", config.Model, false, null);
            }

            await LogRequestAsync(logContext with { Provider = "sqlcoder" }, retryAttempt.RequestJson, retryAttempt.ResponseBody, retryAttempt.StatusCode, true,
                null, config.Model, retryAttempt.DurationMs, config.Endpoint)
                .ConfigureAwait(false);

            return new LlmPlannerResult(true, planJson, null, "sqlcoder", config.Model, false, null);
        }

        await LogRequestAsync(logContext with { Provider = "sqlcoder" }, firstAttempt.RequestJson, firstAttempt.ResponseBody, firstAttempt.StatusCode, true,
            null, config.Model, firstAttempt.DurationMs, config.Endpoint)
            .ConfigureAwait(false);

        return new LlmPlannerResult(true, planJson, null, "sqlcoder", config.Model, false, null);
    }

    private async Task<PlannerHttpAttempt> SendPlannerRequestAsync(
        HttpClient client,
        LlmPlannerSqlCoderOptions config,
        string instructions,
        string message,
        PlannerPrompt prompt,
        CancellationToken cancellationToken)
    {
        var endpoint = config.Endpoint!;
        var model = config.Model;
        var requestJson = BuildRequestJson(config, instructions, message, prompt);
        using var requestContent = new StringContent(requestJson, Encoding.UTF8, "application/json");
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await client.PostAsync(endpoint, requestContent, cancellationToken).ConfigureAwait(false);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            stopwatch.Stop();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Local planner başarısız döndü. Status={StatusCode}, Model={Model}", (int)response.StatusCode, model);
                return PlannerHttpAttempt.Failed(
                    requestJson,
                    responseBody,
                    (int)response.StatusCode,
                    TryExtractPlannerErrorMessage(responseBody) ?? $"Local planner hatası: {(int)response.StatusCode}",
                    "Local planner yanıtı başarısız.",
                    stopwatch.ElapsedMilliseconds);
            }

            return PlannerHttpAttempt.Succeeded(requestJson, responseBody, (int)response.StatusCode, stopwatch.ElapsedMilliseconds);
        }
        catch (TaskCanceledException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(ex, "Local planner timeout/cancel. Model={Model}", model);
            return PlannerHttpAttempt.Failed(
                requestJson,
                null,
                null,
                "Local planner zaman aşımına uğradı veya iptal edildi.",
                "Local planner zaman aşımı veya iptal nedeniyle yanıt veremedi.",
                stopwatch.ElapsedMilliseconds);
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(ex, "Local planner HTTP hatası. Model={Model}", model);
            return PlannerHttpAttempt.Failed(
                requestJson,
                null,
                null,
                "Local planner bağlantı hatası.",
                $"Local planner servisine bağlanılamadı. Endpoint={endpoint}",
                stopwatch.ElapsedMilliseconds);
        }
    }

    private static string BuildRequestJson(LlmPlannerSqlCoderOptions config, string instructions, string message, PlannerPrompt prompt)
    {
        var endpoint = config.Endpoint!;
        var model = config.Model;
        var numCtx = Math.Clamp(config.NumCtx, 2048, 32768);
        var maxOutputTokens = Math.Clamp(config.MaxOutputTokens, 256, 4096);

        if (IsOllamaNativeChatEndpoint(endpoint))
        {
            var nativeChatPayload = new OllamaNativeChatRequest(
                Model: model,
                Messages: prompt.ToMessages(),
                Stream: false,
                Format: "json",
                Options: new OllamaGenerateOptions(
                    Temperature: PlannerTemperature,
                    TopP: PlannerTopP,
                    NumPredict: maxOutputTokens,
                    NumCtx: numCtx));

            return JsonSerializer.Serialize(nativeChatPayload, JsonSerializerOptions.Web);
        }

        if (IsOllamaChatCompletionsEndpoint(endpoint))
        {
            var ollamaChatPayload = new OllamaChatCompletionsRequest(
                Model: model,
                Messages: prompt.ToMessages(),
                Stream: false,
                ResponseFormat: new PlannerResponseFormat("json_object"),
                Format: "json",
                Temperature: PlannerTemperature,
                TopP: PlannerTopP,
                MaxTokens: maxOutputTokens);

            return JsonSerializer.Serialize(ollamaChatPayload, JsonSerializerOptions.Web);
        }

        if (IsOllamaGenerateEndpoint(endpoint))
        {
            var ollamaGeneratePayload = new OllamaGenerateRequest(
                Model: model,
                Prompt: prompt.ToSinglePrompt(),
                Stream: false,
                Format: "json",
                Options: new OllamaGenerateOptions(
                    Temperature: PlannerTemperature,
                    TopP: PlannerTopP,
                    NumPredict: maxOutputTokens,
                    NumCtx: numCtx));

            return JsonSerializer.Serialize(ollamaGeneratePayload, JsonSerializerOptions.Web);
        }

        var sqlCoderPlannerPayload = new SqlCoderPlannerRequest(
            Model: model,
            Instructions: instructions,
            Message: message,
            Prompt: prompt.ToSinglePrompt(),
            Temperature: PlannerTemperature,
            TopP: PlannerTopP,
            MaxTokens: maxOutputTokens);
        return JsonSerializer.Serialize(sqlCoderPlannerPayload, JsonSerializerOptions.Web);
    }

    private static bool IsOllamaNativeChatEndpoint(string endpoint)
        => endpoint.Contains("/api/chat", StringComparison.OrdinalIgnoreCase);

    private static bool IsOllamaChatCompletionsEndpoint(string endpoint)
        => endpoint.Contains("/v1/chat/completions", StringComparison.OrdinalIgnoreCase);

    private static bool IsOllamaGenerateEndpoint(string endpoint)
        => endpoint.Contains("/api/generate", StringComparison.OrdinalIgnoreCase);

    private static string? TryExtractPlannerErrorMessage(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return null;

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (!document.RootElement.TryGetProperty("error", out var errorElement))
                return null;

            if (errorElement.ValueKind == JsonValueKind.String)
            {
                var nestedText = errorElement.GetString();
                if (string.IsNullOrWhiteSpace(nestedText))
                    return null;

                try
                {
                    using var nestedDocument = JsonDocument.Parse(nestedText);
                    if (nestedDocument.RootElement.TryGetProperty("error", out var nestedError)
                        && nestedError.TryGetProperty("message", out var nestedMessage)
                        && nestedMessage.ValueKind == JsonValueKind.String)
                    {
                        return nestedMessage.GetString();
                    }
                }
                catch (JsonException)
                {
                    return nestedText;
                }

                return nestedText;
            }

            if (errorElement.ValueKind == JsonValueKind.Object
                && errorElement.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.String)
            {
                return message.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static PlannerPrompt BuildSinglePlannerPrompt(string plannerInstructions, string userMessage, string? extraInstruction = null)
    {
        var systemBuilder = new StringBuilder();
        systemBuilder.AppendLine(CompactPlannerInstructions(plannerInstructions));

        if (!string.IsNullOrWhiteSpace(extraInstruction))
        {
            systemBuilder.AppendLine(extraInstruction);
        }

        systemBuilder.Append("ONLY OUTPUT VALID JSON. NO OTHER TEXT.");

        var userBuilder = new StringBuilder();
        userBuilder.Append("KULLANICI İSTEĞİ: ").Append(userMessage.Trim());

        return new PlannerPrompt(systemBuilder.ToString(), userBuilder.ToString());
    }

    private static string CompactPlannerInstructions(string plannerInstructions)
    {
        var lines = plannerInstructions.Split('\n', StringSplitOptions.TrimEntries);
        var builder = new StringBuilder(plannerInstructions.Length);
        var previousWasEmpty = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine.Replace("\r", string.Empty).TrimEnd();
            if (line.Length == 0)
            {
                if (previousWasEmpty)
                    continue;

                builder.AppendLine();
                previousWasEmpty = true;
                continue;
            }

            builder.AppendLine(line);
            previousWasEmpty = false;
        }

        return builder.ToString().Trim();
    }

    private static string? TryExtractPlanJson(string? responseBody)
    {
        var fromRaw = LlmPlannerJsonExtractor.ExtractSinglePlanJson(responseBody);
        if (!string.IsNullOrWhiteSpace(fromRaw))
            return fromRaw;

        if (string.IsNullOrWhiteSpace(responseBody))
            return null;

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var probeFields = new[] { "response", "output", "text", "content", "result", "generated_text", "completion" };
            foreach (var field in probeFields)
            {
                if (!root.TryGetProperty(field, out var value))
                    continue;

                if (value.ValueKind == JsonValueKind.String)
                {
                    var candidate = LlmPlannerJsonExtractor.ExtractSinglePlanJson(value.GetString());
                    if (!string.IsNullOrWhiteSpace(candidate))
                        return candidate;
                }
                else
                {
                    var candidate = LlmPlannerJsonExtractor.ExtractSinglePlanJson(value.GetRawText());
                    if (!string.IsNullOrWhiteSpace(candidate))
                        return candidate;
                }
            }

            // Ollama native /api/chat: { "message": { "role": "assistant", "content": "{...}" } }
            if (root.TryGetProperty("message", out var nativeMessage)
                && nativeMessage.ValueKind == JsonValueKind.Object
                && nativeMessage.TryGetProperty("content", out var nativeContent))
            {
                var candidate = nativeContent.ValueKind == JsonValueKind.String
                    ? LlmPlannerJsonExtractor.ExtractSinglePlanJson(nativeContent.GetString())
                    : LlmPlannerJsonExtractor.ExtractSinglePlanJson(nativeContent.GetRawText());

                if (!string.IsNullOrWhiteSpace(candidate))
                    return candidate;
            }

            if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array)
            {
                foreach (var choice in choices.EnumerateArray())
                {
                    if (!choice.TryGetProperty("message", out var messageElement))
                        continue;

                    if (!messageElement.TryGetProperty("content", out var contentElement))
                        continue;

                    var candidate = contentElement.ValueKind == JsonValueKind.String
                        ? LlmPlannerJsonExtractor.ExtractSinglePlanJson(contentElement.GetString())
                        : LlmPlannerJsonExtractor.ExtractSinglePlanJson(contentElement.GetRawText());

                    if (!string.IsNullOrWhiteSpace(candidate))
                        return candidate;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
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
        string? endpoint)
    {
        if (logContext is null)
            return;

        var endpointInfo = endpoint;
        if (logContext.IsFallbackAttempt && !string.IsNullOrWhiteSpace(logContext.FallbackFromProvider))
            endpointInfo = $"{endpoint} (fallback_from={logContext.FallbackFromProvider})";

        var modelInfo = string.IsNullOrWhiteSpace(model)
            ? logContext.Provider
            : $"{logContext.Provider}:{model}";

        try
        {
            await _aiRequestLogService.CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: logContext.CompanyId,
                UserId: logContext.UserId,
                ConversationId: logContext.ConversationId,
                AssistantId: logContext.AssistantId,
                Endpoint: endpointInfo,
                Model: modelInfo,
                RequestBody: requestBody,
                ResponseBody: responseBody,
                StatusCode: statusCode,
                IsSuccess: isSuccess,
                ErrorMessage: errorMessage,
                InputTokens: null,
                OutputTokens: null,
                TotalTokens: null,
                CostUsd: null,
                DurationMs: durationMs));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Local planner request log kaydedilemedi.");
        }
    }

    private sealed record SqlCoderPlannerRequest(
        string Model,
        string Instructions,
        string Message,
        string Prompt,
        double Temperature,
        [property: JsonPropertyName("top_p")] double TopP,
        [property: JsonPropertyName("max_tokens")] int MaxTokens);

    private sealed record PlannerMessage(
        string Role,
        string Content);

    /// <summary>
    /// Instruct modeller için system/user ayrımını taşıyan planner prompt'u.
    /// </summary>
    private sealed record PlannerPrompt(string System, string User)
    {
        public IReadOnlyList<PlannerMessage> ToMessages()
            => [new PlannerMessage("system", System), new PlannerMessage("user", User)];

        public string ToSinglePrompt()
            => string.Concat(System, "\n", User);
    }

    private sealed record OllamaNativeChatRequest(
        string Model,
        IReadOnlyList<PlannerMessage> Messages,
        bool Stream,
        string? Format,
        OllamaGenerateOptions Options);

    private sealed record OllamaChatCompletionsRequest(
        string Model,
        IReadOnlyList<PlannerMessage> Messages,
        bool Stream,
        [property: JsonPropertyName("response_format")] PlannerResponseFormat? ResponseFormat,
        string? Format,
        double Temperature,
        [property: JsonPropertyName("top_p")] double TopP,
        [property: JsonPropertyName("max_tokens")] int MaxTokens);

    private sealed record OllamaGenerateRequest(
        string Model,
        string Prompt,
        bool Stream,
        string? Format,
        OllamaGenerateOptions Options);

    private sealed record OllamaGenerateOptions(
        double Temperature,
        [property: JsonPropertyName("top_p")] double TopP,
        [property: JsonPropertyName("num_predict")] int NumPredict,
        [property: JsonPropertyName("num_ctx")] int NumCtx);

    private sealed record PlannerResponseFormat(string Type);

    private sealed record PlannerHttpAttempt(
        bool Success,
        string RequestJson,
        string? ResponseBody,
        int? StatusCode,
        string? ErrorMessage,
        string UserMessage,
        long DurationMs)
    {
        public static PlannerHttpAttempt Succeeded(
            string requestJson,
            string? responseBody,
            int? statusCode,
            long durationMs)
            => new(true, requestJson, responseBody, statusCode, null, string.Empty, durationMs);

        public static PlannerHttpAttempt Failed(
            string requestJson,
            string? responseBody,
            int? statusCode,
            string errorMessage,
            string userMessage,
            long durationMs)
            => new(false, requestJson, responseBody, statusCode, errorMessage, userMessage, durationMs);
    }
}
