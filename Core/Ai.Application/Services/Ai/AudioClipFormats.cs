#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace Ai.Application.Services;

/// <summary>
/// Tarayıcıların kaydettiği ses biçimleri. Tür dosyanın ilk baytlarından anlaşılır; dosya adına ve bildirilen türe
/// güvenilmez. Sesli mesaj (Web Sitesi AI Asistanı) ve sesli sohbet (AI Sohbet) birlikte kullanır.
/// </summary>
public static class AudioClipFormats
{
    private static readonly IReadOnlyList<(AudioClipFormat Format, Func<byte[], bool> Matches)> Formats =
    [
        (new AudioClipFormat(".webm", "audio/webm"), a => StartsWith(a, 0, 0x1A, 0x45, 0xDF, 0xA3)),
        (new AudioClipFormat(".m4a", "audio/mp4"), a => StartsWith(a, 4, (byte)'f', (byte)'t', (byte)'y', (byte)'p')),
        (new AudioClipFormat(".oga", "audio/ogg"), a => StartsWith(a, 0, (byte)'O', (byte)'g', (byte)'g', (byte)'S')),
    ];

    /// <summary>Kaydın biçimi; tanınmayan (ses olmayan ya da bozuk) dosyada null.</summary>
    public static AudioClipFormat? Detect(byte[]? audio)
        => audio is null ? null : Formats.FirstOrDefault(f => f.Matches(audio)).Format;

    private static bool StartsWith(byte[] audio, int offset, params byte[] signature)
        => audio.Length >= offset + signature.Length && audio.AsSpan(offset, signature.Length).SequenceEqual(signature);
}

/// <summary>Kaydın biçimi: saklanan dosyanın uzantısı ve türü.</summary>
public sealed record AudioClipFormat(string Extension, string ContentType)
{
    /// <summary>Yazıya dökme servisine giden dosya adının uzantısı; servis .oga uzantısını tanımaz.</summary>
    public string TranscriptionExtension => Extension == ".oga" ? ".ogg" : Extension;
}
