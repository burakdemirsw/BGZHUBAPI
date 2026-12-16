#nullable enable

using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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
    ILogger<OpenAiRealtimeClient> logger)
{
    private const string DefaultRoot = "https://api.openai.com/v1";
    private const string ResponsesPath = "/responses";

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => !string.IsNullOrWhiteSpace((await GetSettingsAsync(cancellationToken)).ApiKey);

    /// <summary>Görüşmeyi açar; OpenAI sağlayıcısı tanımlı değilse null, OpenAI kabul etmezse AI_063 fırlatır.</summary>
    public async Task<OpenAiRealtimeCall?> CreateCallAsync(Guid companyId, string sdp, string sessionJson, CancellationToken cancellationToken)
    {
        var settings = await GetSettingsAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            return null;

        var root = ResolveRoot(settings.ApiUrl);
        var url = root + "/realtime/calls";
        string? location = null;
        var usedKey = settings.ApiKey;

        var response = await companyAiKeyRouter.SendAsync(companyId, url, settings.ApiKey, async apiKey =>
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
            using var httpResponse = await client.SendAsync(request, cancellationToken);
            var body = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
            location = httpResponse.Headers.Location?.OriginalString;
            usedKey = apiKey;
            return new LlmHttpResult(httpResponse.StatusCode, body, stopwatch.ElapsedMilliseconds);
        }, cancellationToken);

        var callId = location?.TrimEnd('/').Split('/').LastOrDefault();
        if (!response.IsSuccess || string.IsNullOrWhiteSpace(callId) || string.IsNullOrWhiteSpace(response.Body))
        {
            logger.LogWarning("Canlı sesli görüşme açılamadı. Status={Status} Body={Body}", (int)response.StatusCode, Truncate(response.Body));
            throw AppErrors.AiChatLiveVoiceFailed;
        }

        var callUrl = $"{url}/{Uri.EscapeDataString(callId)}";
        var sidebandUrl = $"{ToWebSocket(root)}/realtime?call_id={Uri.EscapeDataString(callId)}";
        return new OpenAiRealtimeCall(callId, response.Body, usedKey, callUrl + "/hangup", sidebandUrl);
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
