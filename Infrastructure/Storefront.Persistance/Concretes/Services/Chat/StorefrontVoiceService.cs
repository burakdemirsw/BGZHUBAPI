using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <inheritdoc />
public sealed class StorefrontVoiceService(
    ISpeechToTextService speechToTextService,
    IFileUploadService fileUploadService,
    IAiCreditService aiCreditService,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontVoiceService> logger) : IStorefrontVoiceService
{
    private const string FileName = "sesli-mesaj";
    /// <summary>Yazıya dökülen metnin saklanan en fazla uzunluğu (mesaj metninin sınırına sığar).</summary>
    private const int MaxTranscriptLength = 3000;

    /// <summary>Tarayıcıların kaydettiği biçimler; tür dosyanın ilk baytlarından anlaşılır.</summary>
    private static readonly IReadOnlyList<(string Extension, string ContentType, Func<byte[], bool> Matches)> Formats =
    [
        (".webm", "audio/webm", a => StartsWith(a, 0, 0x1A, 0x45, 0xDF, 0xA3)),
        (".m4a", "audio/mp4", a => StartsWith(a, 4, (byte)'f', (byte)'t', (byte)'y', (byte)'p')),
        (".oga", "audio/ogg", a => StartsWith(a, 0, (byte)'O', (byte)'g', (byte)'g', (byte)'S')),
    ];

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public Task<bool> IsTranscriptionEnabledAsync(CancellationToken cancellationToken = default)
        => speechToTextService.IsAvailableAsync(cancellationToken);

    /// <inheritdoc />
    public StorefrontVoiceRecording Read(string? base64, int? durationSeconds)
    {
        // Süreyi tarayıcı ölçer; asıl sınır boyuttur. Son saniyede durdurulan kayıt reddedilmesin diye küçük pay bırakılır.
        var duration = Math.Max(durationSeconds ?? 0, 1);
        var audio = StorefrontBase64.Decode(base64, _options.MaxVoiceBytes, out var isTooLarge);
        if (isTooLarge || duration > _options.MaxVoiceSeconds + 5)
            throw StorefrontErrors.VoiceTooLarge(_options.MaxVoiceSeconds);

        var format = audio is null ? default : Formats.FirstOrDefault(f => f.Matches(audio));
        return audio is null || format.Extension is null
            ? throw StorefrontErrors.VoiceInvalid
            : new StorefrontVoiceRecording(audio, format.Extension, format.ContentType, duration);
    }

    /// <inheritdoc />
    public async Task<string?> StoreAsync(Guid companyId, Guid sessionId, StorefrontVoiceRecording recording, CancellationToken cancellationToken = default)
    {
        try
        {
            using var stream = new MemoryStream(recording.Audio, writable: false);
            var result = await fileUploadService.UploadFileAsync(
                stream, FileName + recording.Extension, recording.ContentType, companyId, FileUploadCategory.Conversation, sessionId, cancellationToken);
            if (result.Success && !string.IsNullOrWhiteSpace(result.Url))
                return result.Url;

            logger.LogWarning("Storefront sesli mesajı saklanamadı. Session={SessionId}, Error={Error}", sessionId, result.Error);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront sesli mesajı saklanamadı. Session={SessionId}", sessionId);
        }
        return null;
    }

    /// <inheritdoc />
    public async Task<string?> TranscribeAsync(
        Guid companyId, Guid sessionId, Guid? userId, StorefrontVoiceRecording recording, CancellationToken cancellationToken = default)
    {
        // Kredi yoksa kayıt yazıya dökülmez; temsilci dinleyebilir
        if (!await aiCreditService.HasCreditAsync(companyId, AppCodes.StorefrontAssistant, cancellationToken))
            return null;

        var text = await speechToTextService.TranscribeAsync(
            new SpeechToTextRequest(
                recording.Audio,
                // Yazıya dökme servisi .oga uzantısını tanımaz
                FileName + (recording.Extension == ".oga" ? ".ogg" : recording.Extension),
                recording.ContentType,
                recording.DurationSeconds,
                new AiRequestLogContext(companyId, userId, Source: AiRequestSources.StorefrontVoice, SourceRecordId: sessionId)),
            cancellationToken);
        return text is { Length: > MaxTranscriptLength } ? text[..MaxTranscriptLength] : text;
    }

    private static bool StartsWith(byte[] audio, int offset, params byte[] signature)
        => audio.Length >= offset + signature.Length && audio.AsSpan(offset, signature.Length).SequenceEqual(signature);
}
