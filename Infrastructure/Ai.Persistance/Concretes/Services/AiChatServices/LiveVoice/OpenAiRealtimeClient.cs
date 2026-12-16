#nullable enable

using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Ai.Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices.LiveVoice;

/// <summary>Açılan görüşme: OpenAI'ın bağlantı cevabı (SDP) ve görüşmeyi izleyip kapatmak için gerekenler.</summary>
public sealed record OpenAiRealtimeCall(string CallId, string Sdp, string ApiKey, string HangupUrl, string SidebandUrl);

/// <summary>
/// OpenAI'ın gerçek zamanlı ses görüşmesini açar (POST /v1/realtime/calls). Anahtarı ve adresi OpenAI sağlayıcısının
/// kaydından gelir; şirketin kendi anahtarı açıksa görüşme onunla açılır ve izleme / kapatma da aynı anahtarla yapılır
/// (OpenAI görüşmeyi açan projeye bağlar).
/// </summary>
public sealed class OpenAiRealtimeClient(
    IHttpClientFactory httpClientFactory,
    IAiChatContextService contextService,
    ICompanyAiKeyRouter companyAiKeyRouter,
    IAiRequestLogService aiRequestLogService,
    ILogger<OpenAiRealtimeClient> logger)
{
    private const string DefaultRoot = "https://api.openai.com/v1";
    private const string ResponsesPath = "/responses";

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => !string.IsNullOrWhiteSpace((await GetSettingsAsync(cancellationToken)).ApiKey);

    /// <summary>
    /// Görüşmeyi açar; OpenAI sağlayıcısı tanımlı değilse null, OpenAI kabul etmezse AI_063 fırlatır. Açılamayan görüşme
    /// OpenAI'ın cevabıyla AI istek loguna yazılır (nedeni oradan okunur).
    /// </summary>
    public async Task<OpenAiRealtimeCall?> CreateCallAsync(
        Guid companyId, Guid userId, string model, string sdp, string sessionJson, CancellationToken cancellationToken)
    {
        var settings = await GetSettingsAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            return null;

        var root = ResolveRoot(settings.ApiUrl);
        var url = root + "/realtime/calls";

        CallAttempt? attempt = null;
        await companyAiKeyRouter.SendAsync(companyId, url, settings.ApiKey, async apiKey =>
        {
            attempt = await SendCallAsync(url, apiKey, sdp, sessionJson, cancellationToken);
            return attempt.Result;
        }, cancellationToken);

        if (attempt is not { IsOpened: true, CallId: { } callId })
        {
            await LogFailureAsync(companyId, userId, model, url, attempt?.Result);
            throw AppErrors.AiChatLiveVoiceFailed;
        }

        var callUrl = $"{url}/{Uri.EscapeDataString(callId)}";
        var sidebandUrl = $"{ToWebSocket(root)}/realtime?call_id={Uri.EscapeDataString(callId)}";
        return new OpenAiRealtimeCall(callId, attempt.Result.Body, attempt.ApiKey, callUrl + "/hangup", sidebandUrl);
    }

    /// <summary>Tek deneme: SDP ve oturum ayarı çok parçalı gövdeyle gider, cevap SDP'dir, görüşmenin kimliği Location'dadır.</summary>
    private async Task<CallAttempt> SendCallAsync(string url, string apiKey, string sdp, string sessionJson, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(LlmHttpTransport.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new MultipartFormDataContent
        {
            { new StringContent(sdp, Encoding.UTF8, "application/sdp"), "sdp" },
            { new StringContent(sessionJson, Encoding.UTF8, "application/json"), "session" },
        };

        var stopwatch = Stopwatch.StartNew();
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var callId = response.Headers.Location?.OriginalString.TrimEnd('/').Split('/').LastOrDefault();
        return new CallAttempt(new LlmHttpResult(response.StatusCode, body, stopwatch.ElapsedMilliseconds), apiKey, callId);
    }

    /// <summary>Log yazılamazsa hata yine kullanıcıya döner; anahtar ve SDP loga yazılmaz, yalnız OpenAI'ın cevabı.</summary>
    private async Task LogFailureAsync(Guid companyId, Guid userId, string model, string url, LlmHttpResult? response)
    {
        const string error = "Canlı sesli görüşme açılamadı.";
        logger.LogWarning("{Error} CompanyId={CompanyId} Status={Status} Body={Body}",
            error, companyId, (int?)response?.StatusCode, Truncate(response?.Body));
        try
        {
            await aiRequestLogService.CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: companyId,
                UserId: userId,
                ConversationId: null,
                AssistantId: null,
                Endpoint: url,
                Model: model,
                RequestBody: null,
                ResponseBody: Truncate(response?.Body),
                StatusCode: (int?)response?.StatusCode,
                IsSuccess: false,
                ErrorMessage: error,
                InputTokens: null,
                OutputTokens: null,
                TotalTokens: null,
                CostUsd: null,
                DurationMs: response?.DurationMs,
                Source: AiRequestSources.AiChatVoice));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI request log kaydedilemedi: {Error}", ex.Message);
        }
    }

    private sealed record CallAttempt(LlmHttpResult Result, string ApiKey, string? CallId)
    {
        public bool IsOpened => Result.IsSuccess && !string.IsNullOrWhiteSpace(CallId) && !string.IsNullOrWhiteSpace(Result.Body);
    }

    private async Task<AiChatProviderSettings> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var providers = await contextService.GetActiveProvidersAsync(cancellationToken);
        return providers.FirstOrDefault(p => AiProviderKind.Resolve(p.Name) == AiProviderKind.OpenAi) is { } provider
            ? await contextService.GetProviderSettingsAsync(provider.Id, cancellationToken)
            : new AiChatProviderSettings();
    }

    /// <summary>Sağlayıcının kayıtlı adresi sohbet ucudur (…/v1/responses); görüşme ucu aynı kökün altındadır.</summary>
    private static string ResolveRoot(string? apiUrl)
        => apiUrl?.Trim().TrimEnd('/') is { } url && url.EndsWith(ResponsesPath, StringComparison.OrdinalIgnoreCase)
            ? url[..^ResponsesPath.Length]
            : DefaultRoot;

    private static string ToWebSocket(string root)
        => root.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "wss://" + root["https://".Length..]
            : root.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "ws://" + root["http://".Length..]
            : root;

    private static string Truncate(string? text) => text is { Length: > 500 } ? text[..500] : text ?? "";
}
