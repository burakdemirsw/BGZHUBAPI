using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ai.Application.Services;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Enums;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// OpenAI Responses API / Ollama / NVIDIA NIM istemci servisi.
/// İstemci, asistanın sağlayıcısının adından (AiProviders.FirmDescription) çözülür; bağlantı ayarları o sağlayıcının
/// AiProviderSettings kayıtlarından IAiChatContextService önbelleği üzerinden okunur. HTTP çağrıları ILlmHttpTransport
/// üzerinden global LLM slotu altında ve 429/5xx için sınırlı tekrar denemeyle yapılır.
/// </summary>
public class OpenAiClientService : IOpenAiClientService
{
    private readonly ILlmHttpTransport _llmHttpTransport;
    private readonly INvidiaService _nvidiaService;
    private readonly IAnthropicChatClient _anthropicChatClient;

    /// <summary>Claude konuşma içindeki araç değişikliğini reddederse bu süre boyunca eski biçim kullanılır.</summary>
    private static readonly TimeSpan InlineToolChangesPause = TimeSpan.FromHours(1);
    private static DateTime _inlineToolChangesPausedUntil = DateTime.MinValue;
    private readonly IAiChatContextService _contextService;
    private readonly IAiRequestLogService _aiRequestLogService;
    private readonly ICompanyAiKeyRouter _companyAiKeyRouter;
    private readonly ICompanyClaudeRouter _companyClaudeRouter;
    private readonly IOptions<AiChatLlmOptions> _chatLlmOptions;
    private readonly AiChatProcessingOptions _processingOptions;
    private readonly ILogger<OpenAiClientService> _logger;

    private const string DefaultApiUrl = "https://api.openai.com/v1/responses";
    private const string DefaultModel = "gpt-4.1-mini";
    private const string EncryptedReasoningInclude = "reasoning.encrypted_content";
    private const string MessageItemType = "message";
    private const string OutputTextType = "output_text";
    private const string WebSearchName = "web_search";

    private static readonly JsonSerializerOptions SnakeCaseWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions SnakeCaseReadOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    // Ollama sınıfları alan adlarını JsonPropertyName ile verir; ortak tool şeması (OpenAiFunctionParameters) ise
    // JSON Schema'nın beklediği küçük harf anahtarlarla (type/properties/required) yazılsın diye camelCase kullanılır.
    private static readonly JsonSerializerOptions OllamaWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions CaseInsensitiveReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public OpenAiClientService(
        ILlmHttpTransport llmHttpTransport,
        INvidiaService nvidiaService,
        IAnthropicChatClient anthropicChatClient,
        IAiChatContextService contextService,
        IAiRequestLogService aiRequestLogService,
        ICompanyAiKeyRouter companyAiKeyRouter,
        ICompanyClaudeRouter companyClaudeRouter,
        IOptions<AiChatLlmOptions> chatLlmOptions,
        IOptions<AiChatProcessingOptions> processingOptions,
        ILogger<OpenAiClientService> logger)
    {
        _llmHttpTransport = llmHttpTransport;
        _nvidiaService = nvidiaService;
        _anthropicChatClient = anthropicChatClient;
        _contextService = contextService;
        _aiRequestLogService = aiRequestLogService;
        _companyAiKeyRouter = companyAiKeyRouter;
        _companyClaudeRouter = companyClaudeRouter;
        _chatLlmOptions = chatLlmOptions;
        _processingOptions = processingOptions.Value;
        _logger = logger;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // PROVIDER ROUTING & SETTINGS
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// İstenen sağlayıcı aktif ve tanınıyorsa onu döner. Aksi halde (sağlayıcısız çağrılar, adı
    /// tanınmayan sağlayıcılar) AiChatLlm:Provider türündeki ilk aktif sağlayıcıya düşer; o türde kayıt yoksa ProviderId null'dır.
    /// </summary>
    private async Task<(string Kind, Guid? ProviderId)> ResolveProviderAsync(Guid? aiProviderId, CancellationToken cancellationToken)
    {
        var providers = await _contextService.GetActiveProvidersAsync(cancellationToken);

        if (aiProviderId is { } requestedId
            && providers.FirstOrDefault(p => p.Id == requestedId) is { } requested
            && AiProviderKind.Resolve(requested.Name) is { } requestedKind)
        {
            return (requestedKind, requested.Id);
        }

        var configuredKind = AiProviderKind.Resolve(_chatLlmOptions.Value.Provider) ?? AiProviderKind.OpenAi;
        var fallbackProvider = providers.FirstOrDefault(p => AiProviderKind.Resolve(p.Name) == configuredKind);
        return (configuredKind, fallbackProvider?.Id);
    }

    // Sağlayıcı DB'de yoksa (ProviderId null) boş ayar/model döner; çağıran config yedeğine düşer.
    private async Task<AiChatProviderSettings> GetProviderSettingsAsync(Guid? providerId, CancellationToken cancellationToken)
        => providerId is { } id
            ? await _contextService.GetProviderSettingsAsync(id, cancellationToken)
            : new AiChatProviderSettings();

    private async Task<AiChatModelInfo?> FindModelAsync(Guid? providerId, string modelCode, CancellationToken cancellationToken)
        => providerId is { } id
            ? await _contextService.FindModelAsync(id, modelCode, cancellationToken)
            : null;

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
        Guid? aiProviderId = null,
        AiCallOptions? callOptions = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var options = callOptions ?? new AiCallOptions();
        var (kind, providerId) = await ResolveProviderAsync(aiProviderId, cancellationToken);

        // Model adayları istenen sağlayıcıya aittir; başka bir sağlayıcıya düşüldüyse onun kendi AiModels listesi kullanılır.
        if (providerId != aiProviderId && providerId is { } routedProviderId)
            modelCandidates = await _contextService.GetOrderedModelCodesAsync(routedProviderId, cancellationToken: cancellationToken);

        return kind switch
        {
            // İnternette arama ve düşünme seviyesi bu ikisinde yoktur; araçlar kapatıldıysa hiç gönderilmez
            AiProviderKind.Nvidia => await SendNvidiaChatCompletionAsync(
                instructions, input, options.IsToolUseClosed ? null : tools, logContext, modelCandidates, providerId, cancellationToken),
            AiProviderKind.Ollama => await SendOllamaChatCompletionAsync(
                instructions, input, options.IsToolUseClosed ? null : tools, logContext, modelCandidates, providerId, cancellationToken),
            AiProviderKind.Anthropic => await SendAnthropicOrFallbackAsync(instructions, input, tools, logContext, modelCandidates, providerId, options, cancellationToken),
            _ => await SendOpenAiChatCompletionAsync(instructions, input, tools, logContext, modelCandidates, providerId, options, cancellationToken)
        };
    }

    private async Task<OpenAiCallResult> SendOpenAiChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates,
        Guid? providerId,
        AiCallOptions options,
        CancellationToken cancellationToken)
    {
        var settings = await GetProviderSettingsAsync(providerId, cancellationToken);
        var configuredModel = _chatLlmOptions.Value.OpenAi.Model;
        var orderedModels = OrderModelCandidates(modelCandidates, string.IsNullOrWhiteSpace(configuredModel) ? DefaultModel : configuredModel);

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            return Failure("OpenAI API Key bulunamadı.");

        var apiUrl = !string.IsNullOrWhiteSpace(settings.ApiUrl) ? settings.ApiUrl : DefaultApiUrl;
        var timeoutSeconds = ResolveTimeoutSeconds(_processingOptions.LlmTimeoutSeconds, options);

        // Model adayları sırayla denenir; her aday için 429/5xx durumunda sınırlı tekrar deneme yapılır.
        for (var modelIndex = 0; modelIndex < orderedModels.Count; modelIndex++)
        {
            var selectedModel = orderedModels[modelIndex];
            var modelInfo = await FindModelAsync(providerId, selectedModel, cancellationToken);
            var attemptLogContext = modelIndex == 0 || logContext is null
                ? logContext
                : logContext with { IsFallbackAttempt = true, FallbackFromProvider = orderedModels[modelIndex - 1] };

            var effort = ResolveEffort(modelInfo, options);
            var requestBody = new OpenAiRequest
            {
                Model = selectedModel,
                Instructions = string.IsNullOrEmpty(instructions) ? null : instructions,
                Input = input,
                Tools = BuildOpenAiTools(tools, options.WebSearch),
                MaxToolCalls = options.WebSearch is { } limits ? limits.MaxSearches + limits.MaxPages : null,
                Temperature = modelInfo?.Temperature,
                TopP = modelInfo?.TopP,
                Reasoning = effort is null ? null : new OpenAiReasoning { Effort = effort },
                Include = effort is null ? null : [EncryptedReasoningInclude],
                // İnternette arayan istek dakikalar sürebilir; aramalar oldukça bildirilsin diye yanıt akışla okunur
                Stream = options is { OnProgress: not null, WebSearch: not null } ? true : null
            };
            requestBody.ToolChoice = options.IsToolUseClosed && requestBody.Tools is not null ? "none" : null;

            var json = JsonSerializer.Serialize(requestBody, SnakeCaseWriteOptions);

            _logger.LogInformation("OpenAI Responses API isteği gönderiliyor: Model={Model}, {InputCount} item, Tools={HasTools}",
                selectedModel, input.Count, tools is { Count: > 0 });

            var http = await SendOpenAiAsync(attemptLogContext, apiUrl, json, settings.ApiKey, timeoutSeconds, selectedModel, StreamProgress(), cancellationToken);

            // Sohbet düşmesin: modelin kabul etmediği isteğe bağlı kısım çıkarılıp yeniden denenir
            while (http.StatusCode == HttpStatusCode.BadRequest
                && DropRejectedPart(requestBody, http.Body, modelInfo?.ReasoningEffort) is { } droppedPart)
            {
                await LogRequestAsync(attemptLogContext, json, http.Body, (int)http.StatusCode,
                    isSuccess: false, errorMessage: $"OpenAI isteği kabul etmedi; {droppedPart} olmadan yeniden denendi.",
                    model: selectedModel, durationMs: http.DurationMs, apiUrl: apiUrl);

                json = JsonSerializer.Serialize(requestBody, SnakeCaseWriteOptions);
                http = await SendOpenAiAsync(attemptLogContext, apiUrl, json, settings.ApiKey, timeoutSeconds, selectedModel, StreamProgress(), cancellationToken);
            }

            Action<AiModelProgress>? StreamProgress() => requestBody.Stream is true ? options.OnProgress : null;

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

            // Yanıt geldiyse token harcanmıştır: çözümlenemese de loglanır
            OpenAiResponseBody? openAiResponse;
            try
            {
                openAiResponse = JsonSerializer.Deserialize<OpenAiResponseBody>(http.Body, SnakeCaseReadOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "OpenAI yanıtı çözümlenemedi. Model={Model}", selectedModel);
                await LogRequestAsync(attemptLogContext, json, http.Body, (int)http.StatusCode,
                    isSuccess: false, errorMessage: UnparsableResponseError,
                    model: selectedModel, durationMs: http.DurationMs, apiUrl: apiUrl);
                return Failure(UnparsableResponseError, selectedModel);
            }

            if (requestBody.Stream is null && options.OnProgress is { } onProgress)
                new OpenAiProgressReader(onProgress).Read(http.Body);

            // Tool call'ları output[type=function_call] itemlarından al
            var toolCalls = ReadToolCalls(openAiResponse?.Output);

            // Yanıt metnini al — function_call varsa message'ı yoksay
            var (assistantMessage, sources) = toolCalls is null or { Count: 0 } ? ReadAnswer(openAiResponse?.Output) : (null, null);
            var webCalls = openAiResponse?.Output?.Where(item => item.Type == OpenAiInputItem.WebSearchCallType).ToList() ?? [];
            // Sayfa açma ve sayfada bulma ücretsizdir
            var webSearchCount = webCalls.Count(IsPaidSearch);

            var usage = openAiResponse?.Usage;
            var inputDetails = usage?.InputTokensDetails;
            var costUsd = settings.AddWebSearchCost(
                usage is null
                    ? null
                    : modelInfo?.CalculateCostUsd(usage.InputTokens, usage.OutputTokens, inputDetails?.CachedTokens, inputDetails?.CacheWriteTokens),
                webSearchCount);

            _logger.LogInformation("OpenAI Responses API yanıtı alındı: {InputTokens} input ({CachedTokens} önbellekten), {OutputTokens} output, ToolCalls={ToolCallCount}, Duration={DurationMs}ms",
                usage?.InputTokens, inputDetails?.CachedTokens ?? 0, usage?.OutputTokens, toolCalls?.Count ?? 0, http.DurationMs);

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
                toolCalls)
            {
                WebSearchCount = webSearchCount,
                HasWebContent = webCalls.Count > 0,
                Sources = sources
            };
        }

        return Failure("OpenAI model adayı bulunamadı.");
    }

    /// <summary>Fonksiyon araçları ve istendiyse OpenAI'ın kendi internet araması; hiçbiri yoksa null.</summary>
    private static List<object>? BuildOpenAiTools(List<OpenAiTool>? tools, AiWebSearchLimits? webSearch)
    {
        List<object> all = [.. tools ?? []];
        if (webSearch is not null)
            all.Add(new OpenAiWebSearchTool());
        return all.Count > 0 ? all : null;
    }

    /// <summary>
    /// Modelin reddettiği isteğe bağlı kısmı istekten çıkarır ve adını döner; çıkarılacak bir şey yoksa null. Düşünme kayıtları
    /// onları üreten modele özeldir (yedek modele geçildiyse reddedilir).
    /// </summary>
    /// <param name="request">Gönderilen istek; yerinde değişir.</param>
    /// <param name="errorBody">OpenAI'ın hata yanıtı.</param>
    /// <param name="ownEffort">Modelin ayarındaki düşünme seviyesi.</param>
    private static string? DropRejectedPart(OpenAiRequest request, string? errorBody, string? ownEffort)
    {
        var error = errorBody ?? string.Empty;
        // Bazı modellerin yanıtı, kuruluş OpenAI'da doğrulanmadıysa akışla alınamaz
        if (request.Stream is not null && error.Contains("stream", StringComparison.OrdinalIgnoreCase))
        {
            request.Stream = null;
            return "akışlı yanıt";
        }

        if (request.MaxToolCalls is not null && error.Contains(WebSearchName, StringComparison.OrdinalIgnoreCase))
        {
            var tools = request.Tools?.Where(tool => tool is not OpenAiWebSearchTool).ToList();
            request.Tools = tools is { Count: > 0 } ? tools : null;
            request.MaxToolCalls = null;
            request.ToolChoice = request.Tools is null ? null : request.ToolChoice;
            return "internette arama";
        }

        if (request.Reasoning is { } reasoning && reasoning.Effort != ownEffort && error.Contains("effort", StringComparison.OrdinalIgnoreCase))
        {
            request.Reasoning = new OpenAiReasoning { Effort = ownEffort };
            return $"seçilen düşünme seviyesi ({reasoning.Effort})";
        }

        if (!request.Input.Exists(IsReasoningItem))
            return null;

        request.Input = WithoutReasoning(request.Input);
        return "düşünme kayıtları";
    }

    private int ResolveTimeoutSeconds(int providerTimeoutSeconds, AiCallOptions options)
    {
        var timeoutSeconds = Math.Max(providerTimeoutSeconds, options.MinTimeoutSeconds);
        return options.WebSearch is null ? timeoutSeconds : Math.Max(timeoutSeconds, _processingOptions.WebSearchTimeoutSeconds);
    }

    /// <summary>Modelin ayarında düşünme seviyesi yoksa model seviye almıyordur, istenen seviye de gönderilmez.</summary>
    private static string? ResolveEffort(AiChatModelInfo? model, AiCallOptions options)
        => model?.ReasoningEffort is { } ownEffort ? options.Effort ?? ownEffort : null;

    private static bool IsPaidSearch(OpenAiOutputItem item)
        => item.Action is not { ValueKind: JsonValueKind.Object } action
            || !action.TryGetProperty("type", out var type)
            || type.GetString() == "search";

    /// <summary>Son mesajın metni ve dayandığı sayfalar; model önceki mesajlarda ara cümle yazmış olabilir.</summary>
    private static (string? Text, List<AiAnswerSource>? Sources) ReadAnswer(List<OpenAiOutputItem>? output)
    {
        var message = output?.LastOrDefault(item => item.Type == MessageItemType);
        if (message?.Content?.FirstOrDefault(part => part.Type == OutputTextType) is not { Text: { } text } content)
            return (null, null);

        var citations = (content.Annotations ?? [])
            .Where(annotation => annotation.Type == "url_citation" && !string.IsNullOrWhiteSpace(annotation.Url))
            .Select(annotation => (Url: annotation.Url!, annotation.Title))
            .ToList();
        if (citations.Count == 0)
            return (text, null);

        var builder = new WebAnswerTextBuilder();
        builder.AppendLinkedText(text, citations);
        return builder.Build();
    }

    /// <summary>
    /// Yanıttaki tool çağrılarını sırasıyla okur; her çağrı kendisinden önceki düşünme kayıtlarını taşır. Çağrı yoksa null.
    /// </summary>
    private static List<OpenAiToolCall>? ReadToolCalls(List<OpenAiOutputItem>? output)
    {
        if (output is null)
            return null;

        var hasReasoning = output.Exists(item => item.Type == OpenAiInputItem.ReasoningType);
        var toolCalls = new List<OpenAiToolCall>();
        var pendingReasoning = new List<OpenAiInputItem>();

        foreach (var item in output)
        {
            switch (item.Type)
            {
                case OpenAiInputItem.ReasoningType:
                    pendingReasoning.Add(new OpenAiInputItem
                    {
                        Type = OpenAiInputItem.ReasoningType,
                        Id = item.Id,
                        Summary = item.Summary is { ValueKind: JsonValueKind.Array } summary ? summary : Array.Empty<object>(),
                        EncryptedContent = item.EncryptedContent
                    });
                    break;

                // Düşünme kaydının ardından gelen arama onsuz geri verilirse istek reddedilir
                case OpenAiInputItem.WebSearchCallType when hasReasoning:
                    pendingReasoning.Add(new OpenAiInputItem
                    {
                        Type = OpenAiInputItem.WebSearchCallType,
                        Id = item.Id,
                        Status = item.Status,
                        Action = item.Action
                    });
                    break;

                case nameof(AiMessageSource.function_call):
                    toolCalls.Add(new OpenAiToolCall
                    {
                        Id = item.CallId,  // call_id, function_call_output ile eşleşmek için kullanılır
                        Type = item.Type,
                        Function = new OpenAiFunctionCall { Name = item.Name, Arguments = item.Arguments },
                        ItemId = hasReasoning ? item.Id : null,
                        Reasoning = pendingReasoning.Count > 0 ? pendingReasoning : null
                    });
                    pendingReasoning = [];
                    break;
            }
        }

        return toolCalls.Count > 0 ? toolCalls : null;
    }

    private static bool IsReasoningItem(OpenAiInputItem item)
        => item.Type is OpenAiInputItem.ReasoningType or OpenAiInputItem.WebSearchCallType;

    /// <summary>
    /// Input'un düşünme kayıtları (aralarındaki internet aramalarıyla) ve onlara bağlı kayıt kimlikleri çıkarılmış kopyası;
    /// verilen liste değişmez.
    /// </summary>
    private static List<OpenAiInputItem> WithoutReasoning(List<OpenAiInputItem> input)
        => input
            .Where(item => !IsReasoningItem(item))
            .Select(item => item.Id is null
                ? item
                : new OpenAiInputItem
                {
                    Role = item.Role,
                    Content = item.Content,
                    Type = item.Type,
                    CallId = item.CallId,
                    Name = item.Name,
                    Arguments = item.Arguments,
                    Output = item.Output
                })
            .ToList();

    private async Task<OpenAiCallResult> SendOllamaChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates,
        Guid? providerId,
        CancellationToken cancellationToken)
    {
        // Öncelik: sağlayıcının AiProviderSettings kayıtları (api_url, timeout_seconds) → AiChatLlm:Ollama.
        var config = _chatLlmOptions.Value.Ollama;
        var providerSettings = await GetProviderSettingsAsync(providerId, cancellationToken);
        var endpoint = !string.IsNullOrWhiteSpace(providerSettings.ApiUrl) ? providerSettings.ApiUrl : config.Endpoint;

        if (string.IsNullOrWhiteSpace(endpoint))
            return Failure("Ollama endpoint ayarı eksik.");

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out _))
            return Failure("Ollama endpoint ayarı geçerli bir URL değil.");

        var model = OrderModelCandidates(modelCandidates, config.Model).FirstOrDefault();
        if (model is null)
            return Failure("Ollama sağlayıcısında aktif model (AiModels) tanımlı değil.");

        var timeoutSeconds = Math.Clamp(providerSettings.TimeoutSeconds ?? config.TimeoutSeconds, 5, 300);
        var modelInfo = await FindModelAsync(providerId, model, cancellationToken);

        var requestBody = new OllamaChatRequest
        {
            Model = model,
            Messages = MapToOllamaMessages(instructions, input),
            Stream = false,
            Tools = MapToOllamaTools(tools),
            Options = modelInfo is { Temperature: null, TopP: null } or null
                ? null
                : new OllamaChatOptions { Temperature = modelInfo.Temperature, TopP = modelInfo.TopP }
        };

        var json = JsonSerializer.Serialize(requestBody, OllamaWriteOptions);

        _logger.LogInformation("Ollama chat isteği gönderiliyor. Model={Model}, MessageCount={MessageCount}, Tools={HasTools}",
            model, requestBody.Messages.Count, requestBody.Tools is { Count: > 0 });

        var ollamaLogContext = logContext is null ? null : logContext with { Provider = AiProviderKind.Ollama };
        var http = await SendWithFailureLogAsync(ollamaLogContext, endpoint, json, apiKey: null, timeoutSeconds, model, cancellationToken);

        if (!http.IsSuccess)
        {
            await LogRequestAsync(ollamaLogContext, json, http.Body, (int)http.StatusCode,
                isSuccess: false, errorMessage: $"Ollama API hatası: {http.StatusCode}",
                model: model, durationMs: http.DurationMs, apiUrl: endpoint);

            return Failure($"Ollama API hatası: {http.StatusCode}", model);
        }

        OllamaChatResponse? ollamaResponse;
        try
        {
            ollamaResponse = JsonSerializer.Deserialize<OllamaChatResponse>(http.Body, CaseInsensitiveReadOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Ollama yanıtı çözümlenemedi. Model={Model}", model);
            await LogRequestAsync(ollamaLogContext, json, http.Body, (int)http.StatusCode,
                isSuccess: false, errorMessage: UnparsableResponseError,
                model: model, durationMs: http.DurationMs, apiUrl: endpoint);
            return Failure(UnparsableResponseError, model);
        }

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

    /// <summary>
    /// İsteği Claude'a gönderir; Claude cevap veremezse (kredi bitti, erişilemiyor, anahtar yok, cevabı reddetti) aynı isteği
    /// aktif OpenAI sağlayıcısına geçirir. Geçiş istek loglarında "fallback_from=anthropic" olarak görünür.
    /// </summary>
    private async Task<OpenAiCallResult> SendAnthropicOrFallbackAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates,
        Guid? providerId,
        AiCallOptions options,
        CancellationToken cancellationToken)
    {
        var result = await SendAnthropicChatCompletionAsync(instructions, input, tools, logContext, modelCandidates, providerId, options, cancellationToken);
        if (result.Success)
            return result;

        var providers = await _contextService.GetActiveProvidersAsync(cancellationToken);
        if (providers.FirstOrDefault(p => AiProviderKind.Resolve(p.Name) == AiProviderKind.OpenAi) is not { } openAi)
            return result;

        _logger.LogWarning("Claude cevap veremedi, istek OpenAI'a geçiriliyor. Error={Error}", result.Error);

        var fallbackLogContext = logContext is null
            ? null
            : logContext with { Provider = AiProviderKind.OpenAi, IsFallbackAttempt = true, FallbackFromProvider = AiProviderKind.Anthropic };
        var openAiModels = await _contextService.GetOrderedModelCodesAsync(openAi.Id, cancellationToken: cancellationToken);
        return await SendOpenAiChatCompletionAsync(
            instructions, WithoutReasoning(input), tools, fallbackLogContext, openAiModels, openAi.Id, options, cancellationToken);
    }

    private async Task<OpenAiCallResult> SendAnthropicChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates,
        Guid? providerId,
        AiCallOptions options,
        CancellationToken cancellationToken)
    {
        var config = _chatLlmOptions.Value.Anthropic;
        var settings = await GetProviderSettingsAsync(providerId, cancellationToken);
        var sharedApiKey = string.IsNullOrWhiteSpace(settings.ApiKey) ? config.ApiKey : settings.ApiKey;
        var route = await _companyClaudeRouter.FindRouteAsync(logContext?.CompanyId, cancellationToken);
        if (string.IsNullOrWhiteSpace(sharedApiKey) && route is null)
            return Failure("Claude API anahtarı bulunamadı.");

        // Yalnız seçilen model denenir: diğer Claude modelleri kat kat pahalıdır, kendiliğinden onlara geçilmez.
        if (OrderModelCandidates(modelCandidates, config.Model).FirstOrDefault() is not { } model)
            return Failure("Claude sağlayıcısında aktif model (AiModels) tanımlı değil.");

        var modelInfo = await FindModelAsync(providerId, model, cancellationToken);
        var pricing = new AnthropicPricing(modelInfo, settings);
        var claudeLogContext = logContext is null ? null : logContext with { Provider = AiProviderKind.Anthropic };
        var request = new AnthropicChatRequest(
            sharedApiKey?.Trim() ?? string.Empty,
            settings.ApiUrl,
            ResolveTimeoutSeconds(settings.TimeoutSeconds ?? _processingOptions.LlmTimeoutSeconds, options),
            model,
            modelInfo?.OutputTokenLimit,
            ResolveEffort(modelInfo, options),
            instructions,
            input,
            // Soru sürerken değişen araçlar konuşmanın içinde verilir; araç listesi sorunun ilk isteğindeki gibi kalır
            options.InitialTools ?? tools)
        {
            WebSearch = options.WebSearch,
            IsToolUseClosed = options.IsToolUseClosed,
            IsLongAnswer = options.IsLongAnswer,
            OnProgress = options.OnProgress,
            CurrentTools = tools,
            AreToolChangesFlattened = DateTime.UtcNow < _inlineToolChangesPausedUntil
        };

        var result = await SendAnthropicAsync(
            route is null ? request : request with { ApiKey = route.ApiKey, BaseUrl = route.BaseUrl, WorkspaceId = route.WorkspaceId },
            claudeLogContext, pricing, cancellationToken);

        // Claude şirketin çalışma alanını kabul etmezse istek ortak anahtarla yinelenir; limit dolması gibi diğer hatalarda geçilmez.
        if (route is not null && logContext is not null && !string.IsNullOrWhiteSpace(sharedApiKey)
            && AnthropicAdminClient.IsWorkspaceRejected(result.StatusCode))
        {
            result = await SendAnthropicAsync(request, claudeLogContext, pricing, cancellationToken);
            if (result.IsSuccess)
                await _companyClaudeRouter.MarkRejectedAsync(logContext.CompanyId, cancellationToken);
        }

        if (!result.IsSuccess)
            return Failure(result.Error ?? "Claude isteği başarısız.", model);

        return new OpenAiCallResult(
            true,
            result.Text,
            null,
            result.Model ?? model,
            result.ResponseId,
            result.InputTokens,
            result.OutputTokens,
            result.InputTokens + result.OutputTokens,
            pricing.CalculateCostUsd(result),
            result.ToolCalls)
        {
            WebSearchCount = result.WebSearchCount,
            HasWebContent = result.HasWebContent,
            Sources = result.Sources
        };
    }

    /// <summary>
    /// İsteği gönderir ve loglar. Düşünme blokları onları üreten modele ve değişmemiş geçmişe bağlıdır; reddedilirse sohbet
    /// düşmesin diye istek onlarsız yinelenir.
    /// </summary>
    private async Task<AnthropicChatResult> SendAnthropicAsync(
        AnthropicChatRequest request,
        AiRequestLogContext? logContext,
        AnthropicPricing pricing,
        CancellationToken cancellationToken)
    {
        var result = await _anthropicChatClient.SendAsync(request, cancellationToken);
        await LogAnthropicAsync(logContext, result, pricing);
        if (result.IsCanceled)
            throw new OperationCanceledException(cancellationToken);

        // Konuşmanın içinde araç değiştirme reddedildi: bir süre eski biçim (güncel araç listesi, talimata ekli metin) kullanılır
        if (result.StatusCode == (int)HttpStatusCode.BadRequest && request.HasInlineToolChanges)
        {
            _inlineToolChangesPausedUntil = DateTime.UtcNow.Add(InlineToolChangesPause);
            _logger.LogWarning("Claude konuşma içindeki araç değişikliğini kabul etmedi; istek eski biçimde yineleniyor. Error={Error}", result.Error);
            result = await _anthropicChatClient.SendAsync(request with { AreToolChangesFlattened = true, IsThinkingIncluded = false }, cancellationToken);
            await LogAnthropicAsync(logContext, result, pricing);
            return result.IsCanceled ? throw new OperationCanceledException(cancellationToken) : result;
        }

        if (result.StatusCode != (int)HttpStatusCode.BadRequest || request.Input.All(item => item.ProviderContentJson is null))
            return result;

        result = await _anthropicChatClient.SendAsync(request with { IsThinkingIncluded = false }, cancellationToken);
        await LogAnthropicAsync(logContext, result, pricing);
        return result.IsCanceled ? throw new OperationCanceledException(cancellationToken) : result;
    }

    /// <summary>Claude isteğinin maliyeti: token'lar modelin, internet araması sağlayıcının fiyatıyla.</summary>
    private sealed record AnthropicPricing(AiChatModelInfo? Model, AiChatProviderSettings Provider)
    {
        public decimal? CalculateCostUsd(AnthropicChatResult result) => Provider.AddWebSearchCost(
            Model?.CalculateCostUsd(result.InputTokens, result.OutputTokens, result.CachedTokens, result.CacheWriteTokens, result.LongestPromptTokens),
            result.WebSearchCount);
    }

    /// <summary>İsteği loglar. Gönderilmeyen istek (Claude kısa süre atlanıyor) loglanmaz; reddedilen cevabın token'ı da maliyete girer.</summary>
    private async Task LogAnthropicAsync(AiRequestLogContext? logContext, AnthropicChatResult result, AnthropicPricing pricing)
    {
        if (result.IsSkipped)
            return;

        var hasUsage = result.InputTokens is not null;
        await LogRequestAsync(logContext, result.RequestBody, result.ResponseBody, result.StatusCode,
            isSuccess: result.IsSuccess, errorMessage: result.Error,
            model: result.Model, durationMs: result.DurationMs,
            inputTokens: result.InputTokens, outputTokens: result.OutputTokens,
            totalTokens: hasUsage ? result.InputTokens + result.OutputTokens : null,
            costUsd: hasUsage ? pricing.CalculateCostUsd(result) : null,
            apiUrl: result.ApiUrl);
    }

    private async Task<OpenAiCallResult> SendNvidiaChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools,
        AiRequestLogContext? logContext,
        IReadOnlyList<string>? modelCandidates,
        Guid? providerId,
        CancellationToken cancellationToken)
    {
        // Bağlantı (anahtar/URL/token limiti/fiyat) NvidiaService tarafından providerId'nin SQL kayıtlarından çözülür.
        var orderedModels = OrderModelCandidates(modelCandidates, _chatLlmOptions.Value.Nvidia.Model);
        if (orderedModels.Count == 0)
            return Failure("NVIDIA sağlayıcısında aktif model (AiModels) tanımlı değil.");

        var messages = MapToNvidiaMessages(instructions, input);
        var nvidiaTools = MapToNvidiaTools(tools);
        var nvidiaLogContext = logContext is null ? null : logContext with { Provider = AiProviderKind.Nvidia };

        // Model adayları sırayla denenir; 429/5xx tekrar denemesi transport katmanında yapılır.
        for (var modelIndex = 0; modelIndex < orderedModels.Count; modelIndex++)
        {
            var selectedModel = orderedModels[modelIndex];
            var attemptLogContext = modelIndex == 0 || nvidiaLogContext is null
                ? nvidiaLogContext
                : nvidiaLogContext with { IsFallbackAttempt = true, FallbackFromProvider = orderedModels[modelIndex - 1] };

            var request = new NvidiaChatCompletionRequest(
                messages,
                Model: selectedModel,
                Tools: nvidiaTools,
                ToolChoice: nvidiaTools is null ? null : "auto");

            NvidiaChatCompletionResult result;
            var stopwatch = Stopwatch.StartNew();
            try
            {
                result = await _nvidiaService.SendChatCompletionAsync(request, providerId, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                // İstek gövdesi ve adres NvidiaService içinde kurulur; yanıt gelmediği için yalnız hata yazılır
                await LogRequestAsync(attemptLogContext, requestBody: null, responseBody: null, statusCode: null,
                    isSuccess: false, errorMessage: DescribeTransportFailure(ex, cancellationToken),
                    model: selectedModel, durationMs: stopwatch.ElapsedMilliseconds, apiUrl: "nvidia");
                throw;
            }

            // StatusCode yoksa HTTP isteği hiç atılmadı (ör. sağlayıcı/anahtar eksik); diğer modelleri denemek anlamsız.
            if (result.StatusCode is null)
                return Failure(result.Error ?? "NVIDIA isteği gönderilemedi.", selectedModel);

            var choiceMessage = result.Response?.Choices?.FirstOrDefault()?.Message;
            if (!result.IsSuccess || result.Response is null || choiceMessage is null)
            {
                var error = result.Error ?? "NVIDIA yanıtında mesaj bulunamadı.";
                await LogRequestAsync(attemptLogContext, result.RequestBody, result.ResponseBody, result.StatusCode,
                    isSuccess: false, errorMessage: error,
                    model: selectedModel, durationMs: result.DurationMs, apiUrl: result.ApiUrl);

                if (modelIndex < orderedModels.Count - 1)
                {
                    _logger.LogWarning(
                        "NVIDIA model isteği başarısız. Sonraki modele geçiliyor. FailedModel={FailedModel}, NextModel={NextModel}, StatusCode={StatusCode}",
                        selectedModel, orderedModels[modelIndex + 1], result.StatusCode);
                    continue;
                }

                return Failure(error, selectedModel);
            }

            var toolCalls = choiceMessage.ToolCalls is { Count: > 0 }
                ? choiceMessage.ToolCalls.Select(MapFromNvidiaToolCall).ToList()
                : null;
            var usage = result.Response.Usage;
            var model = result.Response.Model ?? selectedModel;

            await LogRequestAsync(attemptLogContext, result.RequestBody, result.ResponseBody, result.StatusCode,
                isSuccess: true, errorMessage: null,
                model: model, durationMs: result.DurationMs,
                inputTokens: usage?.PromptTokens, outputTokens: usage?.CompletionTokens,
                totalTokens: usage?.TotalTokens, costUsd: result.CostUsd, apiUrl: result.ApiUrl);

            return new OpenAiCallResult(
                true,
                toolCalls is null ? choiceMessage.Content : null,
                null,
                model,
                result.Response.Id,
                usage?.PromptTokens,
                usage?.CompletionTokens,
                usage?.TotalTokens,
                result.CostUsd,
                toolCalls);
        }

        return Failure("NVIDIA model adayı bulunamadı.");
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // HELPERS (model seçimi, mesaj dönüşümü, loglama)
    // ══════════════════════════════════════════════════════════════════════════════

    private static OpenAiCallResult Failure(string error, string? model = null)
        => new(false, null, error, model, null, null, null, null, null, null);

    private const string UnparsableResponseError = "AI yanıtı çözümlenemedi.";

    /// <summary>OpenAI isteğini şirketin kendi anahtarıyla, yoksa ortak anahtarla gönderir.</summary>
    /// <param name="onStreamProgress">İstek akış istiyorsa dolu; yanıt gelirken olanlar bununla bildirilir.</param>
    private Task<LlmHttpResult> SendOpenAiAsync(
        AiRequestLogContext? logContext,
        string apiUrl,
        string json,
        string sharedApiKey,
        int timeoutSeconds,
        string model,
        Action<AiModelProgress>? onStreamProgress,
        CancellationToken cancellationToken)
        => _companyAiKeyRouter.SendAsync(logContext?.CompanyId, apiUrl, sharedApiKey,
            apiKey => SendWithFailureLogAsync(logContext, apiUrl, json, apiKey, timeoutSeconds, model, cancellationToken, onStreamProgress),
            cancellationToken);

    /// <summary>
    /// LLM isteğini gönderir. Taşıma katmanı tekrar denemeler bitince bağlantı hatası / zaman aşımı / iptali fırlatır;
    /// bu durumda da başarısız log satırı yazılır (yanıt yoktur) ve hata çağırana aynen fırlatılır.
    /// </summary>
    private async Task<LlmHttpResult> SendWithFailureLogAsync(
        AiRequestLogContext? logContext,
        string apiUrl,
        string json,
        string? apiKey,
        int timeoutSeconds,
        string model,
        CancellationToken cancellationToken,
        Action<AiModelProgress>? onStreamProgress = null)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            return onStreamProgress is null
                ? await _llmHttpTransport.SendAsync(HttpMethod.Post, apiUrl, json, apiKey, timeoutSeconds, cancellationToken)
                : await _llmHttpTransport.SendStreamAsync(
                    apiUrl, json, apiKey, timeoutSeconds, (stream, token) => new OpenAiProgressReader(onStreamProgress).ReadAsync(stream, token), cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            await LogRequestAsync(logContext, json, responseBody: null, statusCode: null,
                isSuccess: false, errorMessage: DescribeTransportFailure(ex, cancellationToken),
                model: model, durationMs: stopwatch.ElapsedMilliseconds, apiUrl: apiUrl);
            throw;
        }
    }

    private static string DescribeTransportFailure(Exception ex, CancellationToken cancellationToken)
    {
        var message = ex switch
        {
            OperationCanceledException when cancellationToken.IsCancellationRequested => "AI isteği iptal edildi.",
            OperationCanceledException => "AI isteği zaman aşımına uğradı.",
            _ => $"AI sağlayıcısına bağlanılamadı: {ex.Message}"
        };

        // AiRequestLogs.ErrorMessage en fazla 500 karakter
        return message.Length <= 500 ? message : message[..500];
    }

    /// <summary>
    /// Asistan sağlayıcısındaki model kodlarını öncelik sırasıyla tekilleştirir; hiç model yoksa config modeli kullanılır.
    /// </summary>
    private static List<string> OrderModelCandidates(IReadOnlyList<string>? modelCandidates, string fallbackModel)
    {
        var orderedModels = (modelCandidates ?? Array.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (orderedModels.Count == 0 && !string.IsNullOrWhiteSpace(fallbackModel))
            orderedModels.Add(fallbackModel.Trim());

        return orderedModels;
    }

    /// <summary>
    /// Responses API input'unu chat tarzı (system/user/assistant/tool) mesaj listesine çevirir.
    /// Ollama ve NVIDIA aynı akışı paylaşır; yalnızca mesaj tipleri fabrikalarla sağlayıcıya özgü üretilir.
    /// </summary>
    private static List<TMessage> MapToChatMessages<TMessage>(
        string? instructions,
        List<OpenAiInputItem> input,
        Func<string, string, TMessage> createTextMessage,
        Func<OpenAiInputItem, TMessage> createToolCallMessage,
        Func<OpenAiInputItem, TMessage> createToolResultMessage)
    {
        var messages = new List<TMessage>();

        if (!string.IsNullOrWhiteSpace(instructions))
            messages.Add(createTextMessage("system", instructions));

        foreach (var item in input)
        {
            if (!string.IsNullOrWhiteSpace(item.Role))
                messages.Add(createTextMessage(item.Role, ConvertInputContentToText(item.Content)));
            else if (string.Equals(item.Type, nameof(AiMessageSource.function_call), StringComparison.OrdinalIgnoreCase))
                messages.Add(createToolCallMessage(item));
            else if (string.Equals(item.Type, nameof(AiMessageSource.function_call_output), StringComparison.OrdinalIgnoreCase))
                messages.Add(createToolResultMessage(item));
        }

        return messages;
    }

    private static List<OllamaChatMessage> MapToOllamaMessages(string? instructions, List<OpenAiInputItem> input)
        => MapToChatMessages(
            instructions,
            input,
            (role, content) => new OllamaChatMessage { Role = role, Content = content },
            item => new OllamaChatMessage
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
            },
            item => new OllamaChatMessage
            {
                Role = "tool",
                Content = item.Output ?? string.Empty,
                ToolCallId = item.CallId
            });

    /// <summary>
    /// NVIDIA OpenAI chat completions sözleşmesini kullanır: tool argümanları JSON string olarak gider.
    /// </summary>
    private static List<NvidiaChatMessage> MapToNvidiaMessages(string? instructions, List<OpenAiInputItem> input)
        => MapToChatMessages(
            instructions,
            input,
            (role, content) => new NvidiaChatMessage(role, content),
            item => new NvidiaChatMessage(
                "assistant",
                string.Empty,
                ToolCalls: [new NvidiaToolCall(item.CallId, "function", new NvidiaFunctionCall(item.Name, item.Arguments ?? "{}"))]),
            item => new NvidiaChatMessage("tool", item.Output ?? string.Empty, ToolCallId: item.CallId));

    private static List<NvidiaTool>? MapToNvidiaTools(List<OpenAiTool>? tools)
    {
        if (tools is null or { Count: 0 })
            return null;

        return tools
            .Select(tool => new NvidiaTool("function", new NvidiaFunctionDefinition(tool.Name, tool.Description, tool.Parameters)))
            .ToList();
    }

    private static OpenAiToolCall MapFromNvidiaToolCall(NvidiaToolCall toolCall)
    {
        var arguments = toolCall.Function?.Arguments;

        return new OpenAiToolCall
        {
            Id = string.IsNullOrWhiteSpace(toolCall.Id) ? $"call_{Guid.NewGuid():N}"[..24] : toolCall.Id,
            Type = "function_call",
            Function = new OpenAiFunctionCall
            {
                Name = toolCall.Function?.Name,
                Arguments = string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments
            }
        };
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

    /// <summary>İsteğin içine gömülü görsel ya da belge ("data:image/jpeg;base64,..."; Claude'da "data":"...").</summary>
    private static readonly Regex InlineFile = new(@"data:[a-z]+/[^;""]+;base64,[^""]+|(?<=""data""\s*:\s*"")[A-Za-z0-9+/=\\]{200,}(?="")", RegexOptions.Compiled);

    /// <summary>Sağlayıcının şifreli düşünme kaydı ve arama sonucu; okunamaz, yalnız sağlayıcıya geri verilir.</summary>
    private static readonly Regex EncryptedText = new(@"(""encrypted_(?:content|index)""\s*:\s*)""[^""]+""", RegexOptions.Compiled);

    /// <summary>
    /// Gömülü dosyaları ve şifreli kayıtları loga yazmaz: log tablosu yüzlerce KB'lık satırlarla şişmesin, müşteri fotoğrafı ve
    /// belgesi logda kalmasın.
    /// </summary>
    private static string? ToLogText(string? body)
        => body is null ? null : EncryptedText.Replace(InlineFile.Replace(body, "[dosya]"), "$1\"[şifreli]\"");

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
                RequestBody: ToLogText(requestBody),
                ResponseBody: ToLogText(responseBody),
                StatusCode: statusCode,
                IsSuccess: isSuccess,
                ErrorMessage: errorMessage,
                InputTokens: inputTokens,
                OutputTokens: outputTokens,
                TotalTokens: totalTokens,
                CostUsd: costUsd,
                DurationMs: durationMs,
                Source: logContext.Source,
                SourceRecordId: logContext.SourceRecordId));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI request log kaydedilemedi: {Error}", ex.Message);
        }
    }

    /// <inheritdoc />
    public (string? Instructions, List<OpenAiInputItem> Input) BuildOpenAiMessages(
        string systemPrompt,
        List<ChatHistoryItem> chatHistory,
        string newMessage,
        string? newMessageFile = null,
        string? newMessageFileType = null,
        IReadOnlyList<OpenAiContentPart>? newMessageFileParts = null)
    {
        var input = new List<OpenAiInputItem>();

        // Sistem prompt'u ve konuşma notlarını instructions olarak birleştir
        var systemParts = new List<string> { systemPrompt };

        var conversationNotes = chatHistory
            .Where(h => h.ItemType == ChatHistoryItemType.ConversationNote && !string.IsNullOrEmpty(h.MessageText))
            .Select(h => h.MessageText!)
            .ToList();

        if (conversationNotes.Count > 0)
            systemParts.Add("ÖNCEKİ KONUŞMALARDAN ALINAN BİLGİLER:\n" + string.Join("\n", conversationNotes));

        var instructions = string.Join("\n\n", systemParts);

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
                // Çağrısı olmayan sonuç isteğin tamamını geçersiz yapar (400)
                if (lastFunctionCallId is null)
                    continue;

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
            else if (item.FileParts is { Count: > 0 } fileParts)
            {
                input.Add(new OpenAiInputItem { Role = role, Content = BuildContentWithFiles(item.MessageText, fileParts) });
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
        if (newMessageFileParts is { Count: > 0 })
        {
            input.Add(new OpenAiInputItem { Role = "user", Content = BuildContentWithFiles(newMessage, newMessageFileParts) });
            return (instructions, input);
        }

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

    private static List<OpenAiContentPart> BuildContentWithFiles(string? text, IReadOnlyList<OpenAiContentPart> fileParts)
        => string.IsNullOrEmpty(text) ? [.. fileParts] : [new OpenAiContentPart { Type = "input_text", Text = text }, .. fileParts];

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

        [JsonPropertyName("options")]
        public OllamaChatOptions? Options { get; set; }
    }

    private sealed class OllamaChatOptions
    {
        [JsonPropertyName("temperature")]
        public decimal? Temperature { get; set; }

        [JsonPropertyName("top_p")]
        public decimal? TopP { get; set; }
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
        /// <summary>Fonksiyon araçları (OpenAiTool) ve OpenAI'ın kendi araçları (OpenAiWebSearchTool).</summary>
        public List<object>? Tools { get; set; }
        public string? ToolChoice { get; set; }
        public bool? Stream { get; set; }
        /// <summary>OpenAI'ın kendi araçlarının toplam çağrısı; fonksiyon araçları sayılmaz.</summary>
        public int? MaxToolCalls { get; set; }
        public decimal? Temperature { get; set; }
        public decimal? TopP { get; set; }
        public OpenAiReasoning? Reasoning { get; set; }
        public List<string>? Include { get; set; }
    }

    private sealed class OpenAiWebSearchTool
    {
        public string Type => WebSearchName;
        public OpenAiUserLocation UserLocation { get; } = new();
    }

    /// <summary>Aramanın sonuçları Türkiye'ye göre sıralansın.</summary>
    private sealed class OpenAiUserLocation
    {
        public string Type => "approximate";
        public string Country => "TR";
        public string Timezone => "Europe/Istanbul";
    }

    /// <summary>Responses API "reasoning" alanı; yalnız düşünme modellerinde (model ayarı reasoning_effort doluysa) gönderilir.</summary>
    private sealed class OpenAiReasoning
    {
        public string? Effort { get; set; }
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
        public string? Type { get; set; }   // "message" | "function_call" | "reasoning" | "web_search_call"
        public string? Id { get; set; }
        public string? CallId { get; set; }
        public string? Name { get; set; }
        public string? Arguments { get; set; }
        public string? Role { get; set; }
        public List<OpenAiOutputContent>? Content { get; set; }
        public JsonElement? Summary { get; set; }
        public string? EncryptedContent { get; set; }
        public string? Status { get; set; }
        public JsonElement? Action { get; set; }
    }

    private class OpenAiOutputContent
    {
        public string? Type { get; set; }   // "output_text"
        public string? Text { get; set; }
        public List<OpenAiAnnotation>? Annotations { get; set; }
    }

    private sealed class OpenAiAnnotation
    {
        public string? Type { get; set; }   // "url_citation"
        public string? Url { get; set; }
        public string? Title { get; set; }
    }

    private class OpenAiUsage
    {
        public int? InputTokens { get; set; }
        public OpenAiInputTokensDetails? InputTokensDetails { get; set; }
        public int? OutputTokens { get; set; }
        public int? TotalTokens { get; set; }
    }

    /// <summary>InputTokens'ın önbellek dağılımı; iki değer de InputTokens'a dahildir.</summary>
    private sealed class OpenAiInputTokensDetails
    {
        public int? CachedTokens { get; set; }
        public int? CacheWriteTokens { get; set; }
    }
}
