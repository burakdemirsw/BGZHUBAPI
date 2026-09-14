using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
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
/// OpenAI Chat Completions API istemci servisi.
/// </summary>
public class OpenAiClientService : IOpenAiClientService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAiProviderSettingRepository _providerSettingRepository;
    private readonly IAiSettingRepository _aiSettingRepository;
    private readonly IAiRequestLogService _aiRequestLogService;
    private readonly IOptions<AiChatLlmOptions> _chatLlmOptions;
    private readonly ILogger<OpenAiClientService> _logger;

    private const string DefaultApiUrl = "https://api.openai.com/v1/responses";
    private const string DefaultModel = "gpt-4.1-mini";
    private const string ProviderOpenAi = "openai";
    private const string ProviderOllama = "ollama";
    private static readonly Guid OpenAIProviderId = Guid.Parse("4965C392-47EF-4EA3-90F0-2929B3C3FEED");

    public OpenAiClientService(
        IHttpClientFactory httpClientFactory,
        IAiProviderSettingRepository providerSettingRepository,
        IAiSettingRepository aiSettingRepository,
        IAiRequestLogService aiRequestLogService,
        IOptions<AiChatLlmOptions> chatLlmOptions,
        ILogger<OpenAiClientService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _providerSettingRepository = providerSettingRepository;
        _aiSettingRepository = aiSettingRepository;
        _aiRequestLogService = aiRequestLogService;
        _chatLlmOptions = chatLlmOptions;
        _logger = logger;
    }

    private async Task<AiProviderSettings> GetProviderSettingsAsync(Guid providerId)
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

    private async Task<Dictionary<string, string>> GetGlobalAiSettingsAsync()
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

    /// <inheritdoc />
    public async Task<OpenAiCallResult> SendChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null,
        IReadOnlyList<string>? modelCandidates = null)
    {
        ArgumentNullException.ThrowIfNull(input);

        var provider = NormalizeProvider(_chatLlmOptions.Value.Provider);
        return provider == ProviderOpenAi
            ? await SendOpenAiChatCompletionAsync(instructions, input, tools, logContext, modelCandidates)
            : await SendOllamaChatCompletionAsync(instructions, input, tools, logContext, modelCandidates);
    }

    private async Task<OpenAiCallResult> SendOpenAiChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null,
        IReadOnlyList<string>? modelCandidates = null)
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

        var selectedModel = orderedModels[0];

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return new OpenAiCallResult(false, null, "OpenAI API Key bulunamadı.", null, null, null, null, null, null, null);
        }

        var apiUrl = !string.IsNullOrWhiteSpace(settings.ApiUrl) ? settings.ApiUrl : DefaultApiUrl;

        using var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        client.Timeout = TimeSpan.FromSeconds(60);

        var requestBody = new OpenAiRequest
        {
            Model = selectedModel,
            Instructions = string.IsNullOrEmpty(instructions) ? null : instructions,
            Input = input,
            Tools = tools,
            Temperature = settings.Temperature,
            TopP = settings.TopP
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
        var response = await client.PostAsync(apiUrl, content);
        var responseJson = await response.Content.ReadAsStringAsync();
        stopwatch.Stop();

        if (!response.IsSuccessStatusCode)
        {
           // _logger.LogError("OpenAI hatası: {StatusCode} - {Response}", response.StatusCode, responseJson);

            await LogRequestAsync(logContext, json, responseJson, (int)response.StatusCode,
                isSuccess: false, errorMessage: $"OpenAI API hatası: {response.StatusCode}",
                model: selectedModel, durationMs: stopwatch.ElapsedMilliseconds, apiUrl: apiUrl);

            if (orderedModels.Count > 1)
            {
                _logger.LogWarning(
                    "OpenAI model isteği başarısız. Sonraki modele geçiliyor. FailedModel={FailedModel}, NextModel={NextModel}, StatusCode={StatusCode}",
                    selectedModel,
                    orderedModels[1],
                    (int)response.StatusCode);

                var nextLogContext = logContext is null
                    ? null
                    : logContext with
                    {
                        IsFallbackAttempt = true,
                        FallbackFromProvider = selectedModel
                    };

                return await SendOpenAiChatCompletionAsync(
                    instructions,
                    input,
                    tools,
                    nextLogContext,
                    orderedModels.Skip(1).ToList());
            }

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
            model: openAiResponse?.Model ?? selectedModel, durationMs: stopwatch.ElapsedMilliseconds,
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
            toolCalls
        );
    }

    private async Task<OpenAiCallResult> SendOllamaChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates)
    {
        var config = _chatLlmOptions.Value.Ollama;
        var globalSettings = await GetGlobalAiSettingsAsync();
        var endpoint = TryGetSettingValue(globalSettings, out var configuredEndpoint, "ollamaendpoint")
            ? configuredEndpoint!
            : config.Endpoint;

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new OpenAiCallResult(false, null, "Ollama endpoint ayarı eksik.", null, null, null, null, null, null, null);
        }

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out _))
        {
            return new OpenAiCallResult(false, null, "Ollama endpoint ayarı geçerli bir URL değil.", null, null, null, null, null, null, null);
        }

        var configuredModel = string.IsNullOrWhiteSpace(config.Model) ? "qwen2.5:7b" : config.Model;
        var model = (modelCandidates ?? Array.Empty<string>())
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))
            ?.Trim() ?? configuredModel;
        var configuredTimeout = TryGetSettingInt(globalSettings, out var timeoutFromSettings, "ollamatimeoutseconds")
            ? timeoutFromSettings
            : config.TimeoutSeconds;
        var timeoutSeconds = Math.Clamp(configuredTimeout, 5, 300);

        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        var requestBody = new OllamaChatRequest
        {
            Model = model,
            Messages = MapToOllamaMessages(instructions, input),
            Stream = false,
            Tools = MapToOllamaTools(tools)
        };

        var jsonOptions = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        var json = JsonSerializer.Serialize(requestBody, jsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        _logger.LogInformation("Ollama chat isteği gönderiliyor. Model={Model}, MessageCount={MessageCount}, Tools={HasTools}",
            model, requestBody.Messages.Count, requestBody.Tools is { Count: > 0 });

        var stopwatch = Stopwatch.StartNew();
        var response = await client.PostAsync(endpoint, content);
        var responseJson = await response.Content.ReadAsStringAsync();
        stopwatch.Stop();

        var ollamaLogContext = logContext with { Provider = ProviderOllama };

        if (!response.IsSuccessStatusCode)
        {
            await LogRequestAsync(ollamaLogContext, json, responseJson, (int)response.StatusCode,
                isSuccess: false, errorMessage: $"Ollama API hatası: {response.StatusCode}",
                model: model, durationMs: stopwatch.ElapsedMilliseconds, apiUrl: endpoint);

            return new OpenAiCallResult(false, null, $"Ollama API hatası: {response.StatusCode}", model, null, null, null, null, null, null);
        }

        var ollamaResponse = JsonSerializer.Deserialize<OllamaChatResponse>(responseJson, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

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

        await LogRequestAsync(ollamaLogContext, json, responseJson, (int)response.StatusCode,
            isSuccess: true, errorMessage: null,
            model: ollamaResponse?.Model ?? model, durationMs: stopwatch.ElapsedMilliseconds,
            inputTokens: promptTokens, outputTokens: completionTokens,
            totalTokens: totalTokens, costUsd: null, apiUrl: endpoint);

        var assistantMessage = toolCalls is { Count: > 0 }
            ? null
            : ollamaResponse?.Message?.Content;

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

        // Son user mesajını bul (aşağıda newMessage olarak ekleniyor)
        var lastUserItem = chatHistory
            .LastOrDefault(h => h.ItemType == ChatHistoryItemType.Message && h.Source?.ToLowerInvariant() == nameof(AiMessageSource.user));

        // function_call/output çiftleri için geçici call_id takibi
        string? lastFunctionCallId = null;

        foreach (var item in chatHistory)
        {
            if (item == lastUserItem)
                continue;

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

        // Yeni kullanıcı mesajını ekle (request'te dosya yoksa history'deki son user mesajının dosyasını kullan)
        var effectiveFile = !string.IsNullOrEmpty(newMessageFile) ? newMessageFile : lastUserItem?.File;
        var effectiveFileType = !string.IsNullOrEmpty(newMessageFile) ? newMessageFileType : lastUserItem?.FileType;

        // Fallback: Son user mesajında da resim yoksa, geçmişteki en son resimli user mesajını bul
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
