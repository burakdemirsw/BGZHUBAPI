using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Ai.Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class OpenAiSpeechToTextService(
    ILlmHttpTransport transport,
    IAiChatContextService contextService,
    IAiRequestLogService aiRequestLogService,
    ICompanyAiKeyRouter companyAiKeyRouter,
    IOptions<SpeechToTextOptions> options,
    ILogger<OpenAiSpeechToTextService> logger) : ISpeechToTextService
{
    private const string DefaultApiUrl = "https://api.openai.com/v1/audio/transcriptions";
    private const string ResponsesPath = "/responses";
    private const string TranscriptionsPath = "/audio/transcriptions";

    private readonly SpeechToTextOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => !string.IsNullOrWhiteSpace((await GetSettingsAsync(cancellationToken)).ApiKey);

    /// <inheritdoc />
    public async Task<string?> TranscribeAsync(SpeechToTextRequest request, CancellationToken cancellationToken = default)
    {
        var settings = await GetSettingsAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            return null;

        var url = ResolveUrl(settings.ApiUrl);
        try
        {
            var response = await companyAiKeyRouter.SendAsync(request.LogContext.CompanyId, url, settings.ApiKey,
                apiKey => transport.SendContentAsync(HttpMethod.Post, url, () => CreateContent(request), apiKey, _options.TimeoutSeconds, cancellationToken),
                cancellationToken);
            var text = response.IsSuccess ? ReadText(response.Body) : null;
            await LogAsync(request, url, response, text, null);
            if (!response.IsSuccess)
                logger.LogWarning("Ses kaydı yazıya dökülemedi. Status={Status}", (int)response.StatusCode);
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ses kaydı yazıya dökülemedi.");
            await LogAsync(request, url, null, null, ex.Message);
            return null;
        }
    }

    private async Task<AiChatProviderSettings> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var providers = await contextService.GetActiveProvidersAsync(cancellationToken);
        return providers.FirstOrDefault(p => AiProviderKind.Resolve(p.Name) == AiProviderKind.OpenAi) is { } provider
            ? await contextService.GetProviderSettingsAsync(provider.Id, cancellationToken)
            : new AiChatProviderSettings();
    }

    /// <summary>Sağlayıcının kayıtlı adresi sohbet ucudur (…/v1/responses); ses ucu aynı kökün altındadır.</summary>
    private static string ResolveUrl(string? apiUrl)
        => apiUrl?.Trim().TrimEnd('/') is { } url && url.EndsWith(ResponsesPath, StringComparison.OrdinalIgnoreCase)
            ? url[..^ResponsesPath.Length] + TranscriptionsPath
            : DefaultApiUrl;

    private MultipartFormDataContent CreateContent(SpeechToTextRequest request)
    {
        var file = new ByteArrayContent(request.Audio);
        file.Headers.ContentType = new MediaTypeHeaderValue(request.ContentType);
        return new MultipartFormDataContent
        {
            { file, "file", request.FileName },
            { new StringContent(_options.Model), "model" },
            { new StringContent(_options.Language), "language" },
            { new StringContent("json"), "response_format" },
        };
    }

    private static string? ReadText(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.TryGetProperty("text", out var text) ? text.GetString() : null;
    }

    /// <summary>Log yazılamazsa mesaj yine gider; ses içeriği loga yazılmaz, yalnız boyutu ve süresi.</summary>
    private async Task LogAsync(SpeechToTextRequest request, string url, LlmHttpResult? response, string? text, string? error)
    {
        try
        {
            var isSuccess = response is { IsSuccess: true };
            await aiRequestLogService.CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: request.LogContext.CompanyId,
                UserId: request.LogContext.UserId,
                ConversationId: null,
                AssistantId: null,
                Endpoint: url,
                Model: _options.Model,
                RequestBody: JsonSerializer.Serialize(new { file = request.FileName, bytes = request.Audio.Length, seconds = request.DurationSeconds }),
                ResponseBody: isSuccess ? JsonSerializer.Serialize(new { text }) : response?.Body,
                StatusCode: response is { } r ? (int)r.StatusCode : null,
                IsSuccess: isSuccess,
                ErrorMessage: error,
                InputTokens: null,
                OutputTokens: null,
                TotalTokens: null,
                CostUsd: isSuccess ? Math.Round(_options.UsdPerMinute * request.DurationSeconds / 60m, 6) : null,
                DurationMs: response?.DurationMs,
                Source: request.LogContext.Source,
                SourceRecordId: request.LogContext.SourceRecordId));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI request log kaydedilemedi: {Error}", ex.Message);
        }
    }
}
