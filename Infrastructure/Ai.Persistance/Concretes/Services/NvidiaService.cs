using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;
using Ai.Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ai.Persistance.Concretes.Services.AiChatServices;

namespace Ai.Persistance.Concretes.Services;
/// <summary>
/// NVIDIA NIM API istemcisi (OpenAI uyumlu Chat Completions).
/// Bağlantı SQL'den çözülür: sağlayıcı AiProviders, api_key/api_url/timeout_seconds AiProviderSettings,
/// model AiModels, token limiti/fiyat/temperature/top_p AiModelSettings. AiChatLlm:Nvidia yalnızca DB'de eksik kalan değerler için yedektir.
/// HTTP çağrıları ILlmHttpTransport üzerinden global LLM slotu ve tekrar deneme politikasıyla yapılır.
/// </summary>
public class NvidiaService : INvidiaService
{
    private const string DefaultBaseUrl = "https://integrate.api.nvidia.com/v1";
    private const string DefaultModel = "qwen/qwen3-next-80b-a3b-instruct";
    private const string ChatCompletionsPath = "/chat/completions";
    private const string ModelsPath = "/models";

    private static readonly JsonSerializerOptions SnakeCaseOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ILlmHttpTransport _llmHttpTransport;
    private readonly IAiChatContextService _contextService;
    private readonly IOptions<AiChatLlmOptions> _chatLlmOptions;
    private readonly ILogger<NvidiaService> _logger;

    public NvidiaService(
        ILlmHttpTransport llmHttpTransport,
        IAiChatContextService contextService,
        IOptions<AiChatLlmOptions> chatLlmOptions,
        ILogger<NvidiaService> logger)
    {
        _llmHttpTransport = llmHttpTransport;
        _contextService = contextService;
        _chatLlmOptions = chatLlmOptions;
        _logger = logger;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CHAT COMPLETION
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<NvidiaChatCompletionResponse> CreateChatCompletionAsync(
        NvidiaChatCompletionRequest request,
        Guid? aiProviderId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var connection = await ResolveConnectionAsync(aiProviderId, cancellationToken)
            ?? throw AppErrors.NvidiaProviderNotFound;

        if (string.IsNullOrWhiteSpace(connection.ApiKey))
            throw AppErrors.NvidiaApiKeyMissing;

        if (!string.IsNullOrWhiteSpace(request.Model) && connection.FindModel(request.Model) is null)
            throw AppErrors.AiModelNotFound;

        var result = await SendAsync(request, connection, cancellationToken);
        if (!result.IsSuccess || result.Response is null)
            throw AppErrors.NvidiaRequestFailed;

        return result.Response;
    }

    /// <inheritdoc />
    public async Task<NvidiaChatCompletionResult> SendChatCompletionAsync(
        NvidiaChatCompletionRequest request,
        Guid? aiProviderId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var connection = await ResolveConnectionAsync(aiProviderId, cancellationToken);
        if (connection is null)
            return ConfigurationFailure("Aktif NVIDIA sağlayıcısı (AiProviders) bulunamadı.");

        if (string.IsNullOrWhiteSpace(connection.ApiKey))
            return ConfigurationFailure("NVIDIA sağlayıcısında api_key ayarı (AiProviderSettings) tanımlı değil.");

        return await SendAsync(request, connection, cancellationToken);
    }

    private async Task<NvidiaChatCompletionResult> SendAsync(
        NvidiaChatCompletionRequest request,
        NvidiaConnection connection,
        CancellationToken cancellationToken)
    {
        var model = ResolveModel(request.Model, connection);
        var modelInfo = connection.FindModel(model);
        var body = request with
        {
            Model = model,
            Temperature = request.Temperature ?? modelInfo?.Temperature,
            TopP = request.TopP ?? modelInfo?.TopP,
            MaxTokens = request.MaxTokens ?? (modelInfo is { OutputTokenLimit: > 0 } ? modelInfo.OutputTokenLimit : null)
        };
        var apiUrl = connection.BaseUrl + ChatCompletionsPath;
        var json = JsonSerializer.Serialize(body, SnakeCaseOptions);

        _logger.LogInformation("NVIDIA chat completion isteği gönderiliyor. ProviderId={ProviderId}, Model={Model}, MessageCount={MessageCount}, Tools={HasTools}",
            connection.ProviderId, body.Model, body.Messages.Count, body.Tools is { Count: > 0 });

        var http = await _llmHttpTransport.SendAsync(HttpMethod.Post, apiUrl, json, connection.ApiKey, connection.TimeoutSeconds, cancellationToken);

        if (!http.IsSuccess)
        {
            _logger.LogWarning("NVIDIA chat completion hatası. StatusCode={StatusCode}, Body={Body}", (int)http.StatusCode, http.Body);
            return new NvidiaChatCompletionResult(false, (int)http.StatusCode, $"NVIDIA API hatası: {http.StatusCode}", null, apiUrl, json, http.Body, http.DurationMs);
        }

        var response = TryDeserialize<NvidiaChatCompletionResponse>(http.Body);
        if (response is null)
            return new NvidiaChatCompletionResult(false, (int)http.StatusCode, "NVIDIA yanıtı çözümlenemedi.", null, apiUrl, json, http.Body, http.DurationMs);

        var costUsd = CalculateCostUsd(modelInfo, response.Usage);

        _logger.LogInformation("NVIDIA chat completion yanıtı alındı. Model={Model}, PromptTokens={PromptTokens}, CompletionTokens={CompletionTokens}, CostUsd={CostUsd}, Duration={DurationMs}ms",
            response.Model, response.Usage?.PromptTokens, response.Usage?.CompletionTokens, costUsd, http.DurationMs);

        return new NvidiaChatCompletionResult(true, (int)http.StatusCode, null, response, apiUrl, json, http.Body, http.DurationMs, costUsd);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // MODELS
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<List<NvidiaModelResponse>> GetModelsAsync(Guid? aiProviderId = null, CancellationToken cancellationToken = default)
    {
        var connection = await ResolveConnectionAsync(aiProviderId, cancellationToken)
            ?? throw AppErrors.NvidiaProviderNotFound;

        // Model kataloğu NVIDIA'da anahtarsız da açıktır; anahtar tanımlıysa yine de gönderilir.
        var http = await _llmHttpTransport.SendAsync(HttpMethod.Get, connection.BaseUrl + ModelsPath, json: null, connection.ApiKey, connection.TimeoutSeconds, cancellationToken);

        if (!http.IsSuccess)
        {
            _logger.LogWarning("NVIDIA model listesi alınamadı. StatusCode={StatusCode}, Body={Body}", (int)http.StatusCode, http.Body);
            throw AppErrors.NvidiaRequestFailed;
        }

        var modelList = TryDeserialize<NvidiaModelListResponse>(http.Body) ?? throw AppErrors.NvidiaRequestFailed;

        return (modelList.Data ?? [])
            .Select(m => m with { IsRegistered = connection.FindModel(m.Id) is not null })
            .OrderByDescending(m => m.IsRegistered)
            .ThenBy(m => m.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CONNECTION (SQL → AiChatLlm:Nvidia yedeği)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// aiProviderId verilirse o sağlayıcı aktif ve NVIDIA türünde olmalıdır; verilmezse ilk aktif NVIDIA sağlayıcısı kullanılır.
    /// Sağlayıcı yoksa null döner.
    /// </summary>
    private async Task<NvidiaConnection?> ResolveConnectionAsync(Guid? aiProviderId, CancellationToken cancellationToken)
    {
        var providers = await _contextService.GetActiveProvidersAsync(cancellationToken);
        var provider = providers.FirstOrDefault(p =>
            (aiProviderId is null || p.Id == aiProviderId) && AiProviderKind.Resolve(p.Name) == AiProviderKind.Nvidia);

        if (provider is null)
            return null;

        var settings = await _contextService.GetProviderSettingsAsync(provider.Id, cancellationToken);
        var models = await _contextService.GetModelsAsync(provider.Id, cancellationToken);
        var fallback = _chatLlmOptions.Value.Nvidia;

        return new NvidiaConnection(
            provider.Id,
            FirstNonEmpty(settings.ApiKey, fallback.ApiKey),
            NormalizeBaseUrl(FirstNonEmpty(settings.ApiUrl, fallback.BaseUrl) ?? DefaultBaseUrl),
            Math.Clamp(settings.TimeoutSeconds ?? fallback.TimeoutSeconds, 5, 300),
            models);
    }

    private string ResolveModel(string? requestedModel, NvidiaConnection connection)
    {
        if (!string.IsNullOrWhiteSpace(requestedModel))
            return requestedModel.Trim();

        return FirstNonEmpty(connection.Models.FirstOrDefault()?.ModelCode, _chatLlmOptions.Value.Nvidia.Model)?.Trim() ?? DefaultModel;
    }

    // Panelde tam uç adresi (…/v1/chat/completions) de girilebilir; /models için kök adrese indirgenir.
    private static string NormalizeBaseUrl(string url)
    {
        var trimmed = url.Trim().TrimEnd('/');
        return trimmed.EndsWith(ChatCompletionsPath, StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^ChatCompletionsPath.Length]
            : trimmed;
    }

    // input_price/output_price 1M token başınadır; fiyat tanımlı değilse maliyet bilinmiyor kabul edilir.
    private static decimal? CalculateCostUsd(AiChatModelInfo? model, NvidiaUsage? usage)
    {
        if (model is null || usage is null || (model.InputPrice is null && model.OutputPrice is null))
            return null;

        return ((usage.PromptTokens ?? 0) * (model.InputPrice ?? 0) + (usage.CompletionTokens ?? 0) * (model.OutputPrice ?? 0)) / 1_000_000m;
    }

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static NvidiaChatCompletionResult ConfigurationFailure(string error)
        => new(false, null, error, null, null, null, null, 0);

    private T? TryDeserialize<T>(string body) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, SnakeCaseOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "NVIDIA yanıtı {Type} olarak çözümlenemedi.", typeof(T).Name);
            return null;
        }
    }

    private sealed record NvidiaModelListResponse(List<NvidiaModelResponse>? Data);

    private sealed record NvidiaConnection(
        Guid ProviderId,
        string? ApiKey,
        string BaseUrl,
        int TimeoutSeconds,
        IReadOnlyList<AiChatModelInfo> Models)
    {
        public AiChatModelInfo? FindModel(string? modelCode)
            => Models.FirstOrDefault(m => string.Equals(m.ModelCode.Trim(), modelCode?.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
