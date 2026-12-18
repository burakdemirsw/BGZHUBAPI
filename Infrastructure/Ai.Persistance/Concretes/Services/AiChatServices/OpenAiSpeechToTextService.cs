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

    /// <summary>
    /// Sesin saniyedeki en yüksek yaklaşık boyutu (128 kbps). Süreyi tarayıcı bildirir; ücret, kaydın boyutundan çıkan en kısa
    /// süreden az hesaplanmaz (25 dakikalık kayıt "1 saniye" diye gönderilse de).
    /// </summary>
    private const int MaxAudioBytesPerSecond = 16_000;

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
            var (text, providerSeconds) = response.IsSuccess ? ReadResult(response.Body) : (null, null);
            await LogAsync(request, url, response, text, null, providerSeconds);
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
            await LogAsync(request, url, null, null, ex.Message, null);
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

    /// <summary>Metin ve sağlayıcının ölçtüğü süre (yalnız süreyle ücretlendiren modellerde döner: usage.type = duration).</summary>
    private static (string? Text, decimal? Seconds) ReadResult(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var text = root.TryGetProperty("text", out var textElement) ? textElement.GetString() : null;
        decimal? seconds = root.TryGetProperty("usage", out var usage)
            && usage.ValueKind == JsonValueKind.Object
            && usage.TryGetProperty("type", out var type) && type.GetString() == "duration"
            && usage.TryGetProperty("seconds", out var value) && value.TryGetDecimal(out var parsed)
                ? parsed
                : null;
        return (text, seconds);
    }

    /// <summary>Ücretlenen süre: sağlayıcı ölçtüyse o, yoksa tarayıcının bildirdiği ile kaydın boyutundan çıkan süreden büyüğü.</summary>
    private static decimal BilledSeconds(SpeechToTextRequest request, decimal? providerSeconds)
        => providerSeconds ?? Math.Max(request.DurationSeconds, request.Audio.Length / (decimal)MaxAudioBytesPerSecond);

    /// <summary>Log yazılamazsa mesaj yine gider; ses içeriği loga yazılmaz, yalnız boyutu ve süresi.</summary>
    private async Task LogAsync(
        SpeechToTextRequest request, string url, LlmHttpResult? response, string? text, string? error, decimal? providerSeconds)
    {
        try
        {
            var isSuccess = response is { IsSuccess: true };
            var billedSeconds = BilledSeconds(request, providerSeconds);
            await aiRequestLogService.CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: request.LogContext.CompanyId,
                UserId: request.LogContext.UserId,
                ConversationId: null,
                AssistantId: null,
                Endpoint: url,
                Model: _options.Model,
                RequestBody: JsonSerializer.Serialize(new
                {
                    file = request.FileName, bytes = request.Audio.Length, seconds = request.DurationSeconds, billedSeconds = Math.Round(billedSeconds, 1)
                }),
                ResponseBody: isSuccess ? JsonSerializer.Serialize(new { text }) : response?.Body,
                StatusCode: response is { } r ? (int)r.StatusCode : null,
                IsSuccess: isSuccess,
                ErrorMessage: error,
                InputTokens: null,
                OutputTokens: null,
                TotalTokens: null,
                CostUsd: isSuccess ? Math.Round(_options.UsdPerMinute * billedSeconds / 60m, 6) : null,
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
