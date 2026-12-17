#nullable enable

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using IAiCreditService = Application.Services.IAiCreditService;

namespace Ai.Persistance.Concretes.Services.AiChatServices.LiveVoice;

/// <summary>İzlenecek görüşme.</summary>
public sealed record AiChatLiveVoiceWatch(
    OpenAiRealtimeCall Call,
    Guid CompanyId,
    Guid UserId,
    string Model,
    int MaxMinutes);

/// <summary>
/// Açık canlı sesli görüşmeleri izler: görüşmeye sunucudan bağlanır (OpenAI "sideband"), her cevabın ve yazıya dökülen her
/// sözün harcamasını loglar (AI kredisinden düşer), kredi bitince ya da süre dolunca görüşmeyi kapatır. İzlenemeyen görüşme açık bırakılmaz;
/// uygulama kapanırken açık görüşmeler kapatılır. Ses bu bağlantıdan geçmez, konuşma metni saklanmaz.
/// </summary>
public interface IAiChatLiveVoiceMonitor
{
    void Watch(AiChatLiveVoiceWatch watch);

    /// <summary>Kullanıcının görüşmesini (callId boşsa bütün görüşmelerini) kapatır.</summary>
    void End(Guid userId, string? callId = null);
}

/// <inheritdoc cref="IAiChatLiveVoiceMonitor" />
public sealed class AiChatLiveVoiceMonitor(
    IServiceScopeFactory scopeFactory,
    IHttpClientFactory httpClientFactory,
    IOptions<AiChatVoiceOptions> options,
    ILogger<AiChatLiveVoiceMonitor> logger) : IAiChatLiveVoiceMonitor, IHostedService, IDisposable
{
    private const int ConnectAttempts = 4;
    private const int ReceiveBufferSize = 16 * 1024;
    private const string TranscriptionCompletedType = "conversation.item.input_audio_transcription.completed";
    private const string TranscriptionFailedType = "conversation.item.input_audio_transcription.failed";
    /// <summary>Kullanıcının sesi 100 ms'de bir token sayılır (OpenAI).</summary>
    private const decimal AudioTokensPerSecond = 10m;
    private static readonly TimeSpan ConnectRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan HangupTimeout = TimeSpan.FromSeconds(10);
    private static readonly byte[] ResponseDoneMarker = Encoding.UTF8.GetBytes("\"response.done\"");
    private static readonly byte[] TranscriptionCompletedMarker = Encoding.UTF8.GetBytes($"\"{TranscriptionCompletedType}\"");
    private static readonly byte[] TranscriptionFailedMarker = Encoding.UTF8.GetBytes($"\"{TranscriptionFailedType}\"");
    private static readonly byte[] ErrorMarker = Encoding.UTF8.GetBytes("\"type\":\"error\"");

    private readonly ConcurrentDictionary<string, WatchedCall> _calls = new();
    private readonly CancellationTokenSource _stopping = new();

    public void Watch(AiChatLiveVoiceWatch watch)
    {
        var watched = new WatchedCall(watch, CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token));
        if (!_calls.TryAdd(watch.Call.CallId, watched))
        {
            watched.Cancellation.Dispose();
            return;
        }

        watched.Cancellation.CancelAfter(TimeSpan.FromMinutes(Math.Clamp(watch.MaxMinutes, 1, 60)));
        watched.Task = Task.Run(() => WatchAsync(watched));
    }

    public void End(Guid userId, string? callId = null)
    {
        foreach (var watched in _calls.Values.Where(c => c.Watch.UserId == userId && (callId is null || c.Watch.Call.CallId == callId)))
            Cancel(watched);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Uygulama kapanırken açık görüşmeler kapatılır: yeniden başlayan uygulama onları izleyemez.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stopping.CancelAsync();
        var running = _calls.Values.Select(c => c.Task).OfType<Task>().ToArray();
        await Task.WhenAny(Task.WhenAll(running), Task.Delay(Timeout.Infinite, cancellationToken));
    }

    public void Dispose() => _stopping.Dispose();

    private async Task WatchAsync(WatchedCall watched)
    {
        var watch = watched.Watch;
        var cancellationToken = watched.Cancellation.Token;
        var isEndedByOpenAi = false;
        try
        {
            using var socket = await ConnectAsync(watch.Call, cancellationToken);
            if (socket is null)
            {
                // Harcaması izlenemeyen görüşme açık kalmaz (finally kapatır)
                logger.LogWarning("Canlı sesli görüşme izlenemedi, kapatılıyor. CallId={CallId}", watch.Call.CallId);
                return;
            }

            isEndedByOpenAi = await ReadEventsAsync(socket, watch, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Süre doldu, kullanıcı kapattı ya da uygulama kapanıyor
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Canlı sesli görüşme izlenirken hata oluştu. CallId={CallId}", watch.Call.CallId);
        }
        finally
        {
            _calls.TryRemove(watch.Call.CallId, out _);
            if (!isEndedByOpenAi)
                await HangupAsync(watch.Call);
            watched.Cancellation.Dispose();
        }
    }

    private async Task<ClientWebSocket?> ConnectAsync(OpenAiRealtimeCall call, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var socket = new ClientWebSocket();
            socket.Options.SetRequestHeader("Authorization", $"Bearer {call.ApiKey}");
            try
            {
                await socket.ConnectAsync(new Uri(call.SidebandUrl), cancellationToken);
                return socket;
            }
            catch (WebSocketException ex)
            {
                socket.Dispose();
                if (attempt >= ConnectAttempts)
                {
                    logger.LogWarning(ex, "Canlı sesli görüşmeye bağlanılamadı. CallId={CallId}", call.CallId);
                    return null;
                }
                await Task.Delay(ConnectRetryDelay, cancellationToken);
            }
        }
    }

    /// <summary>Olayları okur; görüşme OpenAI'da bittiyse true, kredi bittiği için bırakıldıysa false döner.</summary>
    private async Task<bool> ReadEventsAsync(ClientWebSocket socket, AiChatLiveVoiceWatch watch, CancellationToken cancellationToken)
    {
        var buffer = new byte[ReceiveBufferSize];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
                return true;

            message.Write(buffer, 0, result.Count);
            if (!result.EndOfMessage)
                continue;

            var payload = message.ToArray();
            message.SetLength(0);

            if (payload.AsSpan().IndexOf(ResponseDoneMarker) >= 0 && !await HandleResponseDoneAsync(payload, watch))
                return false;
            if (payload.AsSpan().IndexOf(TranscriptionCompletedMarker) >= 0 || payload.AsSpan().IndexOf(TranscriptionFailedMarker) >= 0)
                await HandleTranscriptionAsync(payload, watch);
            if (payload.AsSpan().IndexOf(ErrorMarker) >= 0)
                logger.LogWarning("Canlı sesli görüşmede OpenAI hatası. CallId={CallId} Event={Event}",
                    watch.Call.CallId, Truncate(Encoding.UTF8.GetString(payload)));
        }
    }

    /// <summary>Cevabın harcamasını loglar (kredi düşer); kredi kaldıysa true.</summary>
    private async Task<bool> HandleResponseDoneAsync(byte[] payload, AiChatLiveVoiceWatch watch)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        if (Text(root, "type") != "response.done" || !root.TryGetProperty("response", out var response)
            || !response.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object)
            return true;

        var status = Text(response, "status");
        var isFailed = status == "failed";
        var (inputTokens, outputTokens, costUsd) = Price(usage, options.Value.Live.Prices);

        await LogUsageAsync(watch, watch.Model, new { callId = watch.Call.CallId, responseId = Text(response, "id") }, new CallUsage(
            usage.GetRawText(),
            isFailed,
            isFailed && response.TryGetProperty("status_details", out var details) ? Truncate(details.GetRawText()) : null,
            inputTokens,
            outputTokens,
            costUsd));

        await using var scope = scopeFactory.CreateAsyncScope();
        try
        {
            return await scope.ServiceProvider.GetRequiredService<IAiCreditService>().HasCreditAsync(watch.CompanyId, AppCodes.AiChat);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Canlı sesli görüşmede kredi okunamadı. CallId={CallId}", watch.Call.CallId);
            return true;
        }
    }

    /// <summary>
    /// Kullanıcının yazıya dökülen sözünün harcamasını, dökülemeyen sözün nedenini loglar. Konuşma metni loga yazılmaz.
    /// </summary>
    private async Task HandleTranscriptionAsync(byte[] payload, AiChatLiveVoiceWatch watch)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        var isFailed = Text(root, "type") == TranscriptionFailedType;
        if (!isFailed && Text(root, "type") != TranscriptionCompletedType)
            return;

        var transcription = options.Value.Live.Transcription;
        var usage = Child(root, "usage");
        var error = Child(root, "error");
        await LogUsageAsync(watch, transcription.Model, new { callId = watch.Call.CallId, itemId = Text(root, "item_id") }, new CallUsage(
            usage.ValueKind == JsonValueKind.Object ? usage.GetRawText() : null,
            isFailed,
            isFailed && error.ValueKind == JsonValueKind.Object ? Truncate(error.GetRawText()) : null,
            Number(usage, "input_tokens"),
            Number(usage, "output_tokens"),
            SpeechSeconds(usage) / 60m * transcription.UsdPerMinute));
    }

    /// <summary>Sözün süresi: OpenAI modele göre saniyeyi ya da ses token'ını yazar.</summary>
    private static decimal SpeechSeconds(JsonElement usage)
        => usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("seconds", out var value) && value.TryGetDecimal(out var seconds)
            ? seconds
            : Number(Child(usage, "input_token_details"), "audio_tokens") / AudioTokensPerSecond;

    /// <summary>Harcamayı AI istek loguna yazar (kredi düşer); yazılamazsa görüşme sürer.</summary>
    private async Task LogUsageAsync(AiChatLiveVoiceWatch watch, string model, object request, CallUsage usage)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<IAiRequestLogService>().CreateAsync(new CreateAiRequestLogRequest(
                CompanyId: watch.CompanyId,
                UserId: watch.UserId,
                ConversationId: null,
                AssistantId: null,
                Endpoint: watch.Call.SidebandUrl,
                Model: model,
                RequestBody: JsonSerializer.Serialize(request),
                ResponseBody: usage.Body,
                StatusCode: null,
                IsSuccess: !usage.IsFailed,
                ErrorMessage: usage.Error,
                InputTokens: usage.InputTokens,
                OutputTokens: usage.OutputTokens,
                TotalTokens: usage.InputTokens + usage.OutputTokens,
                CostUsd: Math.Round(usage.CostUsd, 6),
                DurationMs: null,
                Source: AiRequestSources.AiChatVoice));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Canlı sesli görüşmenin harcaması loglanamadı. CallId={CallId}", watch.Call.CallId);
        }
    }

    /// <summary>Cevabın fiyatı: ses ve metin ayrı, önbellekten okunan girdi ucuz fiyatla (OpenAI'ın usage alanları).</summary>
    private static (int InputTokens, int OutputTokens, decimal CostUsd) Price(JsonElement usage, AiChatLiveVoicePrices prices)
    {
        var inputDetails = Child(usage, "input_token_details");
        var cachedDetails = Child(inputDetails, "cached_tokens_details");
        var outputDetails = Child(usage, "output_token_details");

        var input = Number(usage, "input_tokens");
        var output = Number(usage, "output_tokens");
        var audioIn = Number(inputDetails, "audio_tokens");
        var cachedAudioIn = Math.Min(Number(cachedDetails, "audio_tokens"), audioIn);
        var textIn = Math.Max(input - audioIn, 0);
        var cachedTextIn = Math.Min(Number(cachedDetails, "text_tokens") + Number(cachedDetails, "image_tokens"), textIn);
        var audioOut = Number(outputDetails, "audio_tokens");
        var textOut = Math.Max(output - audioOut, 0);

        var cost = (audioIn - cachedAudioIn) * prices.AudioInput
            + cachedAudioIn * prices.CachedAudioInput
            + (textIn - cachedTextIn) * prices.TextInput
            + cachedTextIn * prices.CachedTextInput
            + audioOut * prices.AudioOutput
            + textOut * prices.TextOutput;
        return (input, output, cost / 1_000_000m);
    }

    private async Task HangupAsync(OpenAiRealtimeCall call)
    {
        try
        {
            using var timeout = new CancellationTokenSource(HangupTimeout);
            using var client = httpClientFactory.CreateClient(LlmHttpTransport.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, call.HangupUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", call.ApiKey);
            // Görüşme zaten bittiyse OpenAI 404 döner; sonuç önemli değil
            using var _ = await client.SendAsync(request, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Canlı sesli görüşme kapatılamadı. CallId={CallId}", call.CallId);
        }
    }

    private static void Cancel(WatchedCall watched)
    {
        try
        {
            watched.Cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Görüşme bu arada bitti
        }
    }

    private static JsonElement Child(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var child) ? child : default;

    private static int Number(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number)
            ? number
            : 0;

    private static string? Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string Truncate(string text) => text.Length > 500 ? text[..500] : text;

    /// <summary>Loglanacak harcama: OpenAI'ın usage'ı, varsa hatası, token sayıları ve tutarı.</summary>
    private sealed record CallUsage(string? Body, bool IsFailed, string? Error, int InputTokens, int OutputTokens, decimal CostUsd);

    private sealed class WatchedCall(AiChatLiveVoiceWatch watch, CancellationTokenSource cancellation)
    {
        public AiChatLiveVoiceWatch Watch { get; } = watch;
        public CancellationTokenSource Cancellation { get; } = cancellation;
        public Task? Task { get; set; }
    }
}
