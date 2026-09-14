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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Repositories;
using Application.Services;
using Application.DTOs.Ai;
using Application.DTOs.AiRequestLog;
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
    private readonly IAiRequestLogService _aiRequestLogService;
    private readonly ILogger<OpenAiClientService> _logger;

    private const string DefaultApiUrl = "https://api.openai.com/v1/responses";
    private const string DefaultModel = "gpt-4.1-mini";
    private static readonly Guid OpenAIProviderId = Guid.Parse("4965C392-47EF-4EA3-90F0-2929B3C3FEED");

    public OpenAiClientService(
        IHttpClientFactory httpClientFactory,
        IAiProviderSettingRepository providerSettingRepository,
        IAiRequestLogService aiRequestLogService,
        ILogger<OpenAiClientService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _providerSettingRepository = providerSettingRepository;
        _aiRequestLogService = aiRequestLogService;
        _logger = logger;
    }

    private async Task<AiProviderSettings> GetProviderSettingsAsync(Guid providerId)
    {
        var providerSettings = await _providerSettingRepository
            .GetWhere(ps => ps.AiProviderId == providerId, tracking: false)
            .Include(ps => ps.AiSetting)
            .ToListAsync();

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

        return settings;
    }

    /// <inheritdoc />
    public async Task<OpenAiCallResult> SendChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null)
    {
        var settings = await GetProviderSettingsAsync(OpenAIProviderId);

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
        var response = await client.PostAsync(apiUrl, content);
        var responseJson = await response.Content.ReadAsStringAsync();
        stopwatch.Stop();

        if (!response.IsSuccessStatusCode)
        {
           // _logger.LogError("OpenAI hatası: {StatusCode} - {Response}", response.StatusCode, responseJson);

            await LogRequestAsync(logContext, json, responseJson, (int)response.StatusCode,
                isSuccess: false, errorMessage: $"OpenAI API hatası: {response.StatusCode}",
                model: DefaultModel, durationMs: stopwatch.ElapsedMilliseconds, apiUrl: apiUrl);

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
            totalTokens: usage?.TotalTokens, costUsd: costUsd, apiUrl: apiUrl);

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
