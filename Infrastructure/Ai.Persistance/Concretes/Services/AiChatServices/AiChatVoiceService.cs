#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.LiveVoice;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class AiChatVoiceService(
    ISpeechToTextService speechToTextService,
    IAiCreditService aiCreditService,
    OpenAiRealtimeClient realtimeClient,
    IAiChatLiveVoiceMonitor liveVoiceMonitor,
    IAiChatVoiceSettingService voiceSettings,
    IOptions<AiChatVoiceOptions> options) : IAiChatVoiceService
{
    private const string FileName = "sesli-soru";
    /// <summary>Tarayıcının bağlantı teklifi birkaç KB'dir; çok büyüğü teklif sayılmaz.</summary>
    private const int MaxSdpLength = 32_000;

    private readonly AiChatVoiceOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<AiChatVoiceStatus> GetStatusAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var live = _options.Live;
        var rules = await voiceSettings.ResolveAsync(companyId, cancellationToken);
        var liveStatus = rules.IsLiveEnabled && live.IsEnabled && await realtimeClient.IsAvailableAsync(cancellationToken)
            ? new AiChatLiveVoiceStatus(
                rules.MaxMinutes,
                rules.Voice,
                live.GetVoices().Select(v => new AiChatLiveVoiceChoice(v.Id, v.Name)).ToList())
            : null;
        var isDictationAvailable = rules.IsDictationEnabled && await speechToTextService.IsAvailableAsync(cancellationToken);
        return new AiChatVoiceStatus(isDictationAvailable, _options.MaxSeconds, liveStatus);
    }

    /// <inheritdoc />
    public async Task<string?> TranscribeAsync(Guid companyId, Guid userId, AiChatVoiceClip clip, CancellationToken cancellationToken = default)
    {
        // Süreyi tarayıcı ölçer; asıl sınır boyuttur. Son saniyede biten kayıt reddedilmesin diye küçük pay bırakılır.
        var duration = Math.Max(clip.DurationSeconds, 1);
        if (clip.Audio.Length > _options.MaxBytes || duration > _options.MaxSeconds + 5)
            throw AppErrors.AiChatVoiceTooLong(_options.MaxSeconds);

        var format = AudioClipFormats.Detect(clip.Audio) ?? throw AppErrors.AiChatVoiceInvalid;

        if (!(await voiceSettings.ResolveAsync(companyId, cancellationToken)).IsDictationEnabled)
            throw AppErrors.AiChatDictationDisabled;
        if (!await speechToTextService.IsAvailableAsync(cancellationToken))
            throw AppErrors.AiChatVoiceUnavailable;
        if (!await aiCreditService.HasCreditAsync(companyId, AppCodes.AiChat, cancellationToken))
            throw AppErrors.AiCreditExhausted;

        var text = await speechToTextService.TranscribeAsync(
            new SpeechToTextRequest(
                clip.Audio,
                FileName + format.TranscriptionExtension,
                format.ContentType,
                duration,
                new AiRequestLogContext(companyId, userId, Source: AiRequestSources.AiChatVoice)),
            cancellationToken);
        return text is { Length: > 0 } && text.Length > _options.MaxTranscriptLength ? text[.._options.MaxTranscriptLength] : text;
    }

    /// <inheritdoc />
    public async Task<AiChatLiveVoiceCall> StartLiveAsync(
        Guid companyId, Guid userId, StartAiChatLiveVoiceRequest request, CancellationToken cancellationToken = default)
    {
        var live = _options.Live;
        if (!live.IsEnabled)
            throw AppErrors.AiChatLiveVoiceUnavailable;
        var rules = await voiceSettings.ResolveAsync(companyId, cancellationToken);
        if (!rules.IsLiveEnabled)
            throw AppErrors.AiChatLiveVoiceDisabled;

        // SDP kırpılmaz: OpenAI son satırın satır sonuyla bitmesini ister ("failed to unmarshal SDP: EOF")
        var sdp = request.Sdp?.TrimStart();
        if (string.IsNullOrWhiteSpace(sdp) || sdp.Length > MaxSdpLength || !sdp.StartsWith("v=0", StringComparison.Ordinal))
            throw AppErrors.AiChatLiveVoiceFailed;
        if (!sdp.EndsWith('\n'))
            sdp += "\r\n";
        if (!await aiCreditService.HasCreditAsync(companyId, AppCodes.AiChat, cancellationToken))
            throw AppErrors.AiCreditExhausted;

        // Kullanıcının aynı anda tek görüşmesi olur (başka sekmede ya da pencerede açık kalan kapanır)
        liveVoiceMonitor.End(userId);

        // Kullanıcının seçtiği ses; seçmediyse ya da artık listede yoksa şirketin sesi (o da yoksa genel ayarın)
        var voice = live.GetVoices().FirstOrDefault(v => string.Equals(v.Id, request.Voice, StringComparison.OrdinalIgnoreCase))?.Id
            ?? rules.Voice;
        var session = AiChatLiveVoiceSession.Build(live, voice);
        var call = await realtimeClient.CreateCallAsync(companyId, userId, live.Model, sdp, session, cancellationToken)
            ?? throw AppErrors.AiChatLiveVoiceUnavailable;

        var maxMinutes = rules.MaxMinutes;
        liveVoiceMonitor.Watch(new AiChatLiveVoiceWatch(call, companyId, userId, live.Model, maxMinutes));
        return new AiChatLiveVoiceCall(call.CallId, call.Sdp, maxMinutes, live.Transcription.IsEnabled);
    }

    /// <inheritdoc />
    public Task EndLiveAsync(Guid userId, string callId, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(callId))
            liveVoiceMonitor.End(userId, callId);
        return Task.CompletedTask;
    }
}
