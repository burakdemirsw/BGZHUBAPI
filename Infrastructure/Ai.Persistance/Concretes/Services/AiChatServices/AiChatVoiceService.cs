#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class AiChatVoiceService(
    ISpeechToTextService speechToTextService,
    IAiCreditService aiCreditService,
    IOptions<AiChatVoiceOptions> options) : IAiChatVoiceService
{
    private const string FileName = "sesli-soru";

    private readonly AiChatVoiceOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<AiChatVoiceStatus> GetStatusAsync(CancellationToken cancellationToken = default)
        => new(await speechToTextService.IsAvailableAsync(cancellationToken), _options.MaxSeconds);

    /// <inheritdoc />
    public async Task<string?> TranscribeAsync(Guid companyId, Guid userId, AiChatVoiceClip clip, CancellationToken cancellationToken = default)
    {
        // Süreyi tarayıcı ölçer; asıl sınır boyuttur. Son saniyede biten kayıt reddedilmesin diye küçük pay bırakılır.
        var duration = Math.Max(clip.DurationSeconds, 1);
        if (clip.Audio.Length > _options.MaxBytes || duration > _options.MaxSeconds + 5)
            throw AppErrors.AiChatVoiceTooLong(_options.MaxSeconds);

        var format = AudioClipFormats.Detect(clip.Audio) ?? throw AppErrors.AiChatVoiceInvalid;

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
}
