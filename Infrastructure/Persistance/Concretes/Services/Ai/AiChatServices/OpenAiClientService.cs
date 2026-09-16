using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Application.Repositories;
using Application.Services;
using Application.DTOs.Ai;
using Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Domain.Entities;
using Domain.Enums;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// OpenAI Responses API / Ollama istemci servisi.
/// Sağlayıcı ayarları önbelleklenir, HTTP çağrıları global LLM slotu altında ve 429/5xx için
/// sınırlı tekrar denemeyle yapılır; JsonSerializerOptions örnekleri statik olarak paylaşılır.
/// </summary>
public class OpenAiClientService : IOpenAiClientService
{
    /// <summary>
    /// ServiceRegistration'da bağlantı havuzu ayarlarıyla kaydedilen named HttpClient.
    /// </summary>
    public const string LlmHttpClientName = "ai-chat-llm";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAiProviderSettingRepository _providerSettingRepository;
    private readonly IAiSettingRepository _aiSettingRepository;
    private readonly IAiRequestLogService _aiRequestLogService;
    private readonly IOptions<AiChatLlmOptions> _chatLlmOptions;
    private readonly IMemoryCache _cache;
    private readonly IAiChatConcurrencyLimiter _concurrencyLimiter;
    private readonly AiChatProcessingOptions _processingOptions;
    private readonly ILogger<OpenAiClientService> _logger;

    private const string DefaultApiUrl = "https://api.openai.com/v1/responses";
    private const string DefaultModel = "gpt-4.1-mini";
    private const string ProviderOpenAi = "openai";
    private const string ProviderOllama = "ollama";
    private const string ProviderSettingsCacheKeyPrefix = "aichat:llm:provider:";
    private const string GlobalSettingsCacheKey = "aichat:llm:global";
    private static readonly Guid OpenAIProviderId = Guid.Parse("4965C392-47EF-4EA3-90F0-2929B3C3FEED");

    private static readonly JsonSerializerOptions SnakeCaseWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions SnakeCaseReadOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private static readonly JsonSerializerOptions IgnoreNullWriteOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions CaseInsensitiveReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public OpenAiClientService(
        IHttpClientFactory httpClientFactory,
        IAiProviderSettingRepository providerSettingRepository,
        IAiSettingRepository aiSettingRepository,
        IAiRequestLogService aiRequestLogService,
        IOptions<AiChatLlmOptions> chatLlmOptions,
        IMemoryCache cache,
        IAiChatConcurrencyLimiter concurrencyLimiter,
        IOptions<AiChatProcessingOptions> processingOptions,
        ILogger<OpenAiClientService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _providerSettingRepository = providerSettingRepository;
        _aiSettingRepository = aiSettingRepository;
        _aiRequestLogService = aiRequestLogService;
        _chatLlmOptions = chatLlmOptions;
        _cache = cache;
        _concurrencyLimiter = concurrencyLimiter;
        _processingOptions = processingOptions.Value;
        _logger = logger;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // PROVIDER SETTINGS (cached)
    // ══════════════════════════════════════════════════════════════════════════════

    private Task<AiProviderSettings> GetProviderSettingsAsync(Guid providerId)
        => GetOrCreateCachedAsync($"{ProviderSettingsCacheKeyPrefix}{providerId}", () => LoadProviderSettingsAsync(providerId));

    private Task<Dictionary<string, string>> GetGlobalAiSettingsAsync()
        => GetOrCreateCachedAsync(GlobalSettingsCacheKey, LoadGlobalAiSettingsAsync);

    private async Task<T> GetOrCreateCachedAsync<T>(string key, Func<Task<T>> factory) where T : class
    {
        if (_cache.TryGetValue(key, out T? cached) && cached is not null)
            return cached;

        var value = await factory();
        _cache.Set(key, value, TimeSpan.FromSeconds(Math.Max(1, _processingOptions.ConfigCacheSeconds)));
        return value;
    }

    private async Task<AiProviderSettings> LoadProviderSettingsAsync(Guid providerId)
    {
        var providerSettings = await _providerSettingRepository
            .GetWhere(ps => ps.AiProviderId == providerId, tracking: false)
            .Include(ps => ps.AiSetting)
            .ToListAsync();
        var globalSettings = await GetGlobalAiSettingsAsync();

        var settings = new AiProviderSettings();

        foreach (var ps in providerSettings)
        {
            var settingName = ps.AiSetting?.SettingDescription?.ToLowerInvariant() ?? "";
            var value = ps.AiSetting?.Value;

            if (settingName.Contains("apikey") || settingName.Contains("api_key") || settingName.Contains("key"))
            {
                settings.ApiKey = value;
            }
            else if (settingName.Contains("apiurl") || settingName.Contains("api_url") || settingName.Contains("url") || settingName.Contains("endpoint"))
            {
                settings.ApiUrl = value;
            }
            else if (settingName.Contains("temperature"))
            {
                if (decimal.TryParse(value, out var temp))
                    settings.Temperature = temp;
            }
            else if (settingName.Contains("top_p") || settingName.Contains("topp"))
            {
                if (decimal.TryParse(value, out var topP))
                    settings.TopP = topP;
            }
        }

        if (string.IsNullOrWhiteSpace(settings.ApiKey)
            && TryGetSettingValue(globalSettings, out var globalApiKey, "apikey", "api-key", "api_key", "key"))
        {
            settings.ApiKey = globalApiKey;
        }

        if (string.IsNullOrWhiteSpace(settings.ApiUrl)
            && TryGetSettingValue(globalSettings, out var globalApiUrl, "openaiapiurl", "apiurl", "api_url", "url", "endpoint"))
        {
            settings.ApiUrl = globalApiUrl;
        }

        if (!settings.Temperature.HasValue
            && TryGetSettingDecimal(globalSettings, out var globalTemperature, "temperature", "temparature"))
        {
            settings.Temperature = globalTemperature;
        }

        if (!settings.TopP.HasValue
            && TryGetSettingDecimal(globalSettings, out var globalTopP, "top_p", "topp", "top-p"))
        {
            settings.TopP = globalTopP;
        }

        return settings;
    }

    private async Task<Dictionary<string, string>> LoadGlobalAiSettingsAsync()
    {
        var settings = await _aiSettingRepository
            .GetWhere(s => !s.IsBlocked && s.AiModelId == null, tracking: false)
            .OrderBy(s => s.UpdatedDate)
            .ToListAsync();

        return settings
            .Where(s => !string.IsNullOrWhiteSpace(s.SettingDescription) && !string.IsNullOrWhiteSpace(s.Value))
            .GroupBy(s => NormalizeSettingKey(s.SettingDescription))
            .ToDictionary(g => g.Key, g => g.Last().Value!, StringComparer.OrdinalIgnoreCase);
    }

    private static bool TryGetSettingValue(
        IReadOnlyDictionary<string, string> settings,
        out string? value,
        params string[] keys)
    {
        foreach (var key in keys)
        {
            if (settings.TryGetValue(NormalizeSettingKey(key), out var configuredValue)
                && !string.IsNullOrWhiteSpace(configuredValue))
            {
                value = configuredValue;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static bool TryGetSettingDecimal(
        IReadOnlyDictionary<string, string> settings,
        out decimal value,
        params string[] keys)
    {
        value = default;
        if (!TryGetSettingValue(settings, out var rawValue, keys) || string.IsNullOrWhiteSpace(rawValue))
            return false;

        return decimal.TryParse(rawValue, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(rawValue, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
    }

    private static bool TryGetSettingInt(
        IReadOnlyDictionary<string, string> settings,
        out int value,
        params string[] keys)
    {
        value = default;
        if (!TryGetSettingValue(settings, out var rawValue, keys) || string.IsNullOrWhiteSpace(rawValue))
            return false;

        return int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
            || int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.CurrentCulture, out value);
    }

    private static string NormalizeSettingKey(string key)
    {
        return key
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CHAT COMPLETION
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<OpenAiCallResult> SendChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null,
        IReadOnlyList<string>? modelCandidates = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var provider = NormalizeProvider(_chatLlmOptions.Value.Provider);
        return provider == ProviderOpenAi
            ? await SendOpenAiChatCompletionAsync(instructions, input, tools, logContext, modelCandidates, cancellationToken)
            : await SendOllamaChatCompletionAsync(instructions, input, tools, logContext, modelCandidates, cancellationToken);
    }

    private async Task<OpenAiCallResult> SendOpenAiChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates,
        CancellationToken cancellationToken)
    {
        var settings = await GetProviderSettingsAsync(OpenAIProviderId);
        var configuredModel = _chatLlmOptions.Value.OpenAi.Model;
        var fallbackModel = string.IsNullOrWhiteSpace(configuredModel) ? DefaultModel : configuredModel;
        var orderedModels = (modelCandidates ?? Array.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (orderedModels.Count == 0)
            orderedModels.Add(fallbackModel);

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            return Failure("OpenAI API Key bulunamadı.");

        var apiUrl = !string.IsNullOrWhiteSpace(settings.ApiUrl) ? settings.ApiUrl : DefaultApiUrl;

        // Model adayları sırayla denenir; her aday için 429/5xx durumunda sınırlı tekrar deneme yapılır.
        for (var modelIndex = 0; modelIndex < orderedModels.Count; modelIndex++)
        {
            var selectedModel = orderedModels[modelIndex];
            var attemptLogContext = modelIndex == 0 || logContext is null
                ? logContext
                : logContext with { IsFallbackAttempt = true, FallbackFromProvider = orderedModels[modelIndex - 1] };

            var requestBody = new OpenAiRequest
            {
                Model = selectedModel,
                Instructions = string.IsNullOrEmpty(instructions) ? null : instructions,
                Input = input,
                Tools = tools,
                Temperature = settings.Temperature,
                TopP = settings.TopP
            };

            var json = JsonSerializer.Serialize(requestBody, SnakeCaseWriteOptions);

            _logger.LogInformation("OpenAI Responses API isteği gönderiliyor: Model={Model}, {InputCount} item, Tools={HasTools}",
                selectedModel, input.Count, tools is { Count: > 0 });

            var http = await PostWithRetryAsync(apiUrl, json, settings.ApiKey, _processingOptions.LlmTimeoutSeconds, cancellationToken);

            if (!http.IsSuccess)
            {
                await LogRequestAsync(attemptLogContext, json, http.Body, (int)http.StatusCode,
                    isSuccess: false, errorMessage: $"OpenAI API hatası: {http.StatusCode}",
                    model: selectedModel, durationMs: http.DurationMs, apiUrl: apiUrl);

                if (modelIndex < orderedModels.Count - 1)
                {
                    _logger.LogWarning(
                        "OpenAI model isteği başarısız. Sonraki modele geçiliyor. FailedModel={FailedModel}, NextModel={NextModel}, StatusCode={StatusCode}",
                        selectedModel, orderedModels[modelIndex + 1], (int)http.StatusCode);
                    continue;
                }

                return Failure($"OpenAI API hatası: {http.StatusCode}");
            }

            var openAiResponse = JsonSerializer.Deserialize<OpenAiResponseBody>(http.Body, SnakeCaseReadOptions);

            // Tool call'ları output[type=function_call] itemlarından al
            List<OpenAiToolCall>? toolCalls = null;
            var functionCallItems = openAiResponse?.Output?.Where(o => o.Type == "function_call").ToList();
            if (functionCallItems is { Count: > 0 })
            {
                toolCalls = functionCallItems.Select(fc => new OpenAiToolCall
                {
                    Id = fc.CallId,  // call_id, function_call_output ile eşleşmek için kullanılır
                    Type = "function_call",
                    Function = new OpenAiFunctionCall { Name = fc.Name, Arguments = fc.Arguments }
                }).ToList();
            }

            // Yanıt metnini al — function_call varsa message'ı yoksay
            string? assistantMessage = null;
            if (toolCalls is null or { Count: 0 })
            {
                var messageItem = openAiResponse?.Output?.FirstOrDefault(o => o.Type == "message");
                assistantMessage = messageItem?.Content?.FirstOrDefault(c => c.Type == "output_text")?.Text;
            }

            var usage = openAiResponse?.Usage;
            decimal? costUsd = usage is null
                ? null
                : (usage.InputTokens ?? 0) * 0.00000015m + (usage.OutputTokens ?? 0) * 0.0000006m;

            _logger.LogInformation("OpenAI Responses API yanıtı alındı: {InputTokens} input, {OutputTokens} output, ToolCalls={ToolCallCount}, Duration={DurationMs}ms",
                usage?.InputTokens, usage?.OutputTokens, toolCalls?.Count ?? 0, http.DurationMs);

            await LogRequestAsync(attemptLogContext, json, http.Body, (int)http.StatusCode,
                isSuccess: true, errorMessage: null,
                model: openAiResponse?.Model ?? selectedModel, durationMs: http.DurationMs,
                inputTokens: usage?.InputTokens, outputTokens: usage?.OutputTokens,
                totalTokens: usage?.TotalTokens, costUsd: costUsd, apiUrl: apiUrl);

            return new OpenAiCallResult(
                true,
                assistantMessage,
                null,
                openAiResponse?.Model ?? selectedModel,
                openAiResponse?.Id,
                usage?.InputTokens,
                usage?.OutputTokens,
                usage?.TotalTokens,
                costUsd,
                toolCalls);
        }

        return Failure("OpenAI model adayı bulunamadı.");
    }

    private async Task<OpenAiCallResult> SendOllamaChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates,
        CancellationToken cancellationToken)
    {
        var config = _chatLlmOptions.Value.Ollama;
        var globalSettings = await GetGlobalAiSettingsAsync();
        var endpoint = TryGetSettingValue(globalSettings, out var configuredEndpoint, "ollamaendpoint")
            ? configuredEndpoint!
            : config.Endpoint;

        if (string.IsNullOrWhiteSpace(endpoint))
            return Failure("Ollama endpoint ayarı eksik.");

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out _))
            return Failure("Ollama endpoint ayarı geçerli bir URL değil.");

        var configuredModel = string.IsNullOrWhiteSpace(config.Model) ? "qwen2.5:7b" : config.Model;
        var model = (modelCandidates ?? Array.Empty<string>())
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))
            ?.Trim() ?? configuredModel;
        var configuredTimeout = TryGetSettingInt(globalSettings, out var timeoutFromSettings, "ollamatimeoutseconds")
            ? timeoutFromSettings
            : config.TimeoutSeconds;
        var timeoutSeconds = Math.Clamp(configuredTimeout, 5, 300);

        var requestBody = new OllamaChatRequest
        {
            Model = model,
            Messages = MapToOllamaMessages(instructions, input),
            Stream = false,
            Tools = MapToOllamaTools(tools)
        };

        var json = JsonSerializer.Serialize(requestBody, IgnoreNullWriteOptions);

        _logger.LogInformation("Ollama chat isteği gönderiliyor. Model={Model}, MessageCount={MessageCount}, Tools={HasTools}",
            model, requestBody.Messages.Count, requestBody.Tools is { Count: > 0 });

        var http = await PostWithRetryAsync(endpoint, json, apiKey: null, timeoutSeconds, cancellationToken);
        var ollamaLogContext = logContext is null ? null : logContext with { Provider = ProviderOllama };

        if (!http.IsSuccess)
        {
            await LogRequestAsync(ollamaLogContext, json, http.Body, (int)http.StatusCode,
                isSuccess: false, errorMessage: $"Ollama API hatası: {http.StatusCode}",
                model: model, durationMs: http.DurationMs, apiUrl: endpoint);

            return Failure($"Ollama API hatası: {http.StatusCode}", model);
        }

        var ollamaResponse = JsonSerializer.Deserialize<OllamaChatResponse>(http.Body, CaseInsensitiveReadOptions);

        List<OpenAiToolCall>? toolCalls = null;
        if (ollamaResponse?.Message?.ToolCalls is { Count: > 0 })
        {
            toolCalls = ollamaResponse.Message.ToolCalls
                .Select(tc => new OpenAiToolCall
                {
                    Id = tc.Id ?? $"call_{Guid.NewGuid():N}"[..24],
                    Type = "function_call",
                    Function = new OpenAiFunctionCall
                    {
                        Name = tc.Function?.Name,
                        Arguments = tc.Function?.Arguments.ValueKind == JsonValueKind.Undefined
                            ? "{}"
                            : tc.Function?.Arguments.GetRawText()
                    }
                })
                .ToList();
        }

        var promptTokens = ollamaResponse?.PromptEvalCount;
        var completionTokens = ollamaResponse?.EvalCount;
        var totalTokens = (promptTokens ?? 0) + (completionTokens ?? 0);

        await LogRequestAsync(ollamaLogContext, json, http.Body, (int)http.StatusCode,
            isSuccess: true, errorMessage: null,
            model: ollamaResponse?.Model ?? model, durationMs: http.DurationMs,
            inputTokens: promptTokens, outputTokens: completionTokens,
            totalTokens: totalTokens, costUsd: null, apiUrl: endpoint);

        var assistantMessage = toolCalls is { Count: > 0 } ? null : ollamaResponse?.Message?.Content;

        return new OpenAiCallResult(
            true,
            assistantMessage,
            null,
            ollamaResponse?.Model ?? model,
            ollamaResponse?.CreatedAt,
            promptTokens,
            completionTokens,
            totalTokens,
            null,
            toolCalls);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // HTTP TRANSPORT (limiter + retry)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// LLM endpoint'ine POST atar. Global LLM slotu yalnızca istek süresince tutulur;
    /// 429/5xx, bağlantı hatası ve timeout durumlarında üstel bekleme ile tekrar dener.
    /// </summary>
    private async Task<LlmHttpResult> PostWithRetryAsync(string url, string json, string? apiKey, int timeoutSeconds, CancellationToken cancellationToken)
    {
        var maxRetries = Math.Max(0, _processingOptions.LlmMaxRetries);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var slot = await _concurrencyLimiter.AcquireLlmSlotAsync(cancellationToken);
                using var client = _httpClientFactory.CreateClient(LlmHttpClientName);
                client.Timeout = TimeSpan.FromSeconds(Math.Max(5, timeoutSeconds));
                if (!string.IsNullOrWhiteSpace(apiKey))
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                var stopwatch = Stopwatch.StartNew();
                using var response = await client.PostAsync(url, content, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                stopwatch.Stop();

                var result = new LlmHttpResult(response.StatusCode, body, stopwatch.ElapsedMilliseconds);
                if (result.IsSuccess || attempt >= maxRetries || !IsRetryableStatus(response.StatusCode))
                    return result;

                var delay = ResolveRetryDelay(response.Headers.RetryAfter, attempt);
                _logger.LogWarning("LLM isteği {StatusCode} döndü; {Delay}s sonra tekrar denenecek. Attempt={Attempt}", (int)response.StatusCode, delay.TotalSeconds, attempt + 1);
                await Task.Delay(delay, cancellationToken);
            }
            catch (HttpRequestException ex) when (attempt < maxRetries)
            {
                var delay = ResolveRetryDelay(null, attempt);
                _logger.LogWarning(ex, "LLM bağlantı hatası; {Delay}s sonra tekrar denenecek. Attempt={Attempt}", delay.TotalSeconds, attempt + 1);
                await Task.Delay(delay, cancellationToken);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested && attempt < maxRetries)
            {
                // HttpClient timeout (kullanıcı iptali değil)
                var delay = ResolveRetryDelay(null, attempt);
                _logger.LogWarning(ex, "LLM isteği zaman aşımına uğradı; {Delay}s sonra tekrar denenecek. Attempt={Attempt}", delay.TotalSeconds, attempt + 1);
                await Task.Delay(delay, cancellationToken);
            }
        }
    }

    private static bool IsRetryableStatus(HttpStatusCode statusCode)
        => statusCode == HttpStatusCode.TooManyRequests || (int)statusCode >= 500;

    private static TimeSpan ResolveRetryDelay(RetryConditionHeaderValue? retryAfter, int attempt)
    {
        if (retryAfter?.Delta is { } delta && delta > TimeSpan.Zero && delta <= TimeSpan.FromSeconds(30))
            return delta;

        return TimeSpan.FromSeconds(Math.Pow(2, attempt));
    }

    private static OpenAiCallResult Failure(string error, string? model = null)
        => new(false, null, error, model, null, null, null, null, null, null);

    private readonly record struct LlmHttpResult(HttpStatusCode StatusCode, string Body, long DurationMs)
    {
        public bool IsSuccess => (int)StatusCode is >= 200 and < 300;
    }

    private static string NormalizeProvider(string? provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
            return ProviderOpenAi;

        return provider
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();
    }

    private static List<OllamaChatMessage> MapToOllamaMessages(string? instructions, List<OpenAiInputItem> input)
    {
        var messages = new List<OllamaChatMessage>();

        if (!string.IsNullOrWhiteSpace(instructions))
        {
            messages.Add(new OllamaChatMessage
            {
                Role = "system",
                Content = instructions
            });
        }

        foreach (var item in input)
        {
            if (!string.IsNullOrWhiteSpace(item.Role))
            {
                messages.Add(new OllamaChatMessage
                {
                    Role = item.Role,
                    Content = ConvertInputContentToText(item.Content)
                });

                continue;
            }

            if (string.Equals(item.Type, nameof(AiMessageSource.function_call), StringComparison.OrdinalIgnoreCase))
            {
                messages.Add(new OllamaChatMessage
                {
                    Role = "assistant",
                    Content = string.Empty,
                    ToolCalls =
                    [
                        new OllamaToolCall
                        {
                            Id = item.CallId,
                            Function = new OllamaToolCallFunction
                            {
                                Name = item.Name,
                                Arguments = TryParseToolArguments(item.Arguments)
                            }
                        }
                    ]
                });

                continue;
            }

            if (string.Equals(item.Type, nameof(AiMessageSource.function_call_output), StringComparison.OrdinalIgnoreCase))
            {
                messages.Add(new OllamaChatMessage
                {
                    Role = "tool",
                    Content = item.Output ?? string.Empty,
                    ToolCallId = item.CallId
                });
            }
        }

        return messages;
    }

    private static List<OllamaTool>? MapToOllamaTools(List<OpenAiTool>? tools)
    {
        if (tools is null or { Count: 0 })
            return null;

        return tools
            .Select(tool => new OllamaTool
            {
                Function = new OllamaToolDefinition
                {
                    Name = tool.Name,
                    Description = tool.Description,
                    Parameters = tool.Parameters
                }
            })
            .ToList();
    }

    private static string ConvertInputContentToText(object? content)
    {
        if (content is null)
            return string.Empty;

        if (content is string text)
            return text;

        if (content is List<OpenAiContentPart> parts)
        {
            var textParts = parts
                .Where(part => !string.IsNullOrWhiteSpace(part.Text))
                .Select(part => part.Text!);

            return string.Join("\n", textParts);
        }

        return content.ToString() ?? string.Empty;
    }

    private static JsonElement TryParseToolArguments(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            return JsonSerializer.SerializeToElement(new Dictionary<string, object?>());
        }

        try
        {
            using var document = JsonDocument.Parse(arguments);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(new Dictionary<string, object?>
            {
                ["raw"] = arguments
            });
        }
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
        decimal? costUsd = null,
        string? apiUrl = null)
    {
        if (logContext is null) return;

        var endpointInfo = apiUrl ?? DefaultApiUrl;
        if (logContext.IsFallbackAttempt && !string.IsNullOrWhiteSpace(logContext.FallbackFromProvider))
            endpointInfo = $"{endpointInfo} (fallback_from={logContext.FallbackFromProvider})";

        var hasProviderMetadata = !string.IsNullOrWhiteSpace(logContext.Provider) || logContext.IsFallbackAttempt;
        var providerName = string.IsNullOrWhiteSpace(logContext.Provider) ? "openai" : logContext.Provider;
        var modelInfo = hasProviderMetadata
            ? (string.IsNullOrWhiteSpace(model) ? providerName : $"{providerName}:{model}")
            : model;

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

    /// <inheritdoc />
    public (string? Instructions, List<OpenAiInputItem> Input) BuildOpenAiMessages(
        List<Prompt> prompts,
        List<ChatHistoryItem> chatHistory,
        string newMessage,
        string? newMessageFile = null,
        string? newMessageFileType = null)
    {
        var input = new List<OpenAiInputItem>();

        // System promptları ve konuşma notlarını instructions olarak birleştir
        var systemParts = new List<string>();

        foreach (var prompt in prompts)
            systemParts.Add(prompt.PromptText);

        var conversationNotes = chatHistory
            .Where(h => h.ItemType == ChatHistoryItemType.ConversationNote && !string.IsNullOrEmpty(h.MessageText))
            .Select(h => h.MessageText!)
            .ToList();

        if (conversationNotes.Count > 0)
            systemParts.Add("ÖNCEKİ KONUŞMALARDAN ALINAN BİLGİLER:\n" + string.Join("\n", conversationNotes));

        var instructions = systemParts.Count > 0 ? string.Join("\n\n", systemParts) : null;

        // function_call/output çiftleri için geçici call_id takibi
        string? lastFunctionCallId = null;

        foreach (var item in chatHistory)
        {
            // function_call → Responses API function_call item
            if (item.ItemType == ChatHistoryItemType.FunctionCall)
            {
                lastFunctionCallId = $"call_{item.Id:N}"[..24];
                input.Add(new OpenAiInputItem
                {
                    Type = nameof(AiMessageSource.function_call),
                    CallId = lastFunctionCallId,
                    Name = item.ToolName,
                    Arguments = item.ToolArgs ?? "{}"
                });
                continue;
            }

            // function_call_output → Responses API function_call_output item
            if (item.ItemType == ChatHistoryItemType.FunctionCallOutput)
            {
                input.Add(new OpenAiInputItem
                {
                    Type = nameof(AiMessageSource.function_call_output),
                    CallId = lastFunctionCallId,
                    Output = item.MessageText ?? ""
                });
                lastFunctionCallId = null;
                continue;
            }

            // ConversationNote → instructions'a alındı, burada atla
            if (item.ItemType == ChatHistoryItemType.ConversationNote)
                continue;

            // Normal mesajlar (user, assistant)
            var role = item.Source?.ToLowerInvariant() switch
            {
                "assistant" => "assistant",
                "system" => "system",
                _ => "user"
            };

            // assistant mesajlarında yalnızca output_text geçerli; input_image eklenemez
            if (role == "assistant")
            {
                if (!string.IsNullOrEmpty(item.MessageText))
                {
                    var contentParts = new List<OpenAiContentPart>
                    {
                        new() { Type = "output_text", Text = item.MessageText }
                    };
                    input.Add(new OpenAiInputItem { Role = role, Content = contentParts });
                }
            }
            else if (!string.IsNullOrEmpty(item.File) && IsImageFile(item.FileType))
            {
                var contentParts = new List<OpenAiContentPart>();
                if (!string.IsNullOrEmpty(item.MessageText))
                    contentParts.Add(new OpenAiContentPart { Type = "input_text", Text = item.MessageText });
                contentParts.Add(new OpenAiContentPart { Type = "input_image", ImageUrl = item.File, Detail = "auto" });
                input.Add(new OpenAiInputItem { Role = role, Content = contentParts });
            }
            else
            {
                input.Add(new OpenAiInputItem { Role = role, Content = item.MessageText ?? "" });
            }
        }

        // Eşleşen function_call_output'u olmayan orphaned function_call'ları kaldır
        var outputCallIds = input
            .Where(i => i.Type == "function_call_output")
            .Select(i => i.CallId)
            .ToHashSet();

        input.RemoveAll(i => i.Type == "function_call" && !outputCallIds.Contains(i.CallId));

        // Yeni kullanıcı mesajını ekle
        var effectiveFile = newMessageFile;
        var effectiveFileType = newMessageFileType;

        // Fallback: bu turda resim yoksa, geçmişteki en son resimli user mesajı bağlam olarak eklenir
        if (string.IsNullOrEmpty(effectiveFile) || !IsImageFile(effectiveFileType))
        {
            var recentImageItem = chatHistory
                .Where(h => h.ItemType == ChatHistoryItemType.Message
                    && h.Source?.ToLowerInvariant() == nameof(AiMessageSource.user)
                    && !string.IsNullOrEmpty(h.File)
                    && IsImageFile(h.FileType))
                .LastOrDefault();

            if (recentImageItem is not null)
            {
                effectiveFile = recentImageItem.File;
                effectiveFileType = recentImageItem.FileType;
            }
        }

        if (!string.IsNullOrEmpty(effectiveFile) && IsImageFile(effectiveFileType))
        {
            var contentParts = new List<OpenAiContentPart>();
            if (!string.IsNullOrEmpty(newMessage))
                contentParts.Add(new OpenAiContentPart { Type = "input_text", Text = newMessage });
            contentParts.Add(new OpenAiContentPart { Type = "input_image", ImageUrl = effectiveFile, Detail = "auto" });
            input.Add(new OpenAiInputItem { Role = "user", Content = contentParts });
        }
        else
        {
            input.Add(new OpenAiInputItem { Role = "user", Content = newMessage });
        }

        return (instructions, input);
    }

    private static bool IsImageFile(string? fileType)
    {
        if (string.IsNullOrEmpty(fileType)) return false;

        // Bare "image" (MIME subtype olmadan kaydedilmiş dosyalar)
        if (string.Equals(fileType, "image", StringComparison.OrdinalIgnoreCase))
            return true;

        // MIME type formatı: "image/png", "image/jpeg" vb.
        if (fileType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return true;

        // Uzantı formatı: "jpg", "jpeg", "png", ".png" vb.
        var normalized = fileType.TrimStart('.').ToLowerInvariant();
        return normalized is "jpg" or "jpeg" or "png" or "gif" or "webp" or "bmp" or "svg" or "tiff" or "heic";
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // INTERNAL MODELS (OpenAI/Ollama request/response deserialization)
    // ══════════════════════════════════════════════════════════════════════════════

    private sealed class OllamaChatRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public List<OllamaChatMessage> Messages { get; set; } = [];

        [JsonPropertyName("stream")]
        public bool Stream { get; set; }

        [JsonPropertyName("tools")]
        public List<OllamaTool>? Tools { get; set; }
    }

    private sealed class OllamaChatMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;

        [JsonPropertyName("tool_calls")]
        public List<OllamaToolCall>? ToolCalls { get; set; }

        [JsonPropertyName("tool_call_id")]
        public string? ToolCallId { get; set; }
    }

    private sealed class OllamaTool
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "function";

        [JsonPropertyName("function")]
        public OllamaToolDefinition Function { get; set; } = new();
    }

    private sealed class OllamaToolDefinition
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("parameters")]
        public OpenAiFunctionParameters? Parameters { get; set; }
    }

    private sealed class OllamaChatResponse
    {
        [JsonPropertyName("model")]
        public string? Model { get; set; }

        [JsonPropertyName("created_at")]
        public string? CreatedAt { get; set; }

        [JsonPropertyName("message")]
        public OllamaChatMessage? Message { get; set; }

        [JsonPropertyName("prompt_eval_count")]
        public int? PromptEvalCount { get; set; }

        [JsonPropertyName("eval_count")]
        public int? EvalCount { get; set; }
    }

    private sealed class OllamaToolCall
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("function")]
        public OllamaToolCallFunction? Function { get; set; }
    }

    private sealed class OllamaToolCallFunction
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("arguments")]
        public JsonElement Arguments { get; set; }
    }

    private class OpenAiRequest
    {
        public string Model { get; set; } = DefaultModel;
        public string? Instructions { get; set; }
        public List<OpenAiInputItem> Input { get; set; } = [];
        public List<OpenAiTool>? Tools { get; set; }
        public decimal? Temperature { get; set; }
        public decimal? TopP { get; set; }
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
