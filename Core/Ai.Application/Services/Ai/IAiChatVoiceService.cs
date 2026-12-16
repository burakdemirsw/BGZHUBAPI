#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services;

/// <summary>
/// AI Sohbet'te ses. Sesli sohbet canlıdır (ChatGPT'deki gibi): tarayıcı OpenAI'ın gerçek zamanlı ses modeline WebRTC ile
/// bağlanır, model doğal sesle konuşur ve sözü kesilebilir; şirketle ilgili soruyu AI Sohbet'e sorar (soru ve cevap sohbete
/// yazılır), cevabı sesle anlatır. Bağlantıyı API kurar, harcamayı izleyip AI kredisinden düşer (AI Sohbet). Sesle yazma
/// ise konuşmayı yalnız yazıya döker.
/// </summary>
public interface IAiChatVoiceService
{
    Task<AiChatVoiceStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Kaydı yazıya döker; konuşma anlaşılamadıysa null. Ses olmayan dosyada AI_056, uzun kayıtta AI_057, yazıya dökecek
    /// sağlayıcı yoksa AI_058, kredi bittiyse AI_CREDIT_001 fırlatır.
    /// </summary>
    Task<string?> TranscribeAsync(Guid companyId, Guid userId, AiChatVoiceClip clip, CancellationToken cancellationToken = default);

    /// <summary>
    /// Canlı sesli sohbeti başlatır: tarayıcının bağlantı teklifini (SDP) OpenAI'a iletir, cevabını döner ve görüşmenin
    /// harcamasını izlemeye başlar. Kullanıcının açık görüşmesi varsa kapatılır. Kapalıysa AI_062, OpenAI kabul etmezse
    /// AI_063, kredi bittiyse AI_CREDIT_001 fırlatır.
    /// </summary>
    Task<AiChatLiveVoiceCall> StartLiveAsync(Guid companyId, Guid userId, StartAiChatLiveVoiceRequest request, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının canlı görüşmesini kapatır; görüşme yoksa ya da başkasınınsa bir şey yapmaz.</summary>
    Task EndLiveAsync(Guid userId, string callId, CancellationToken cancellationToken = default);
}

/// <summary>appsettings → "AiChatVoice" (verilmeyen değer varsayılanda kalır).</summary>
public sealed class AiChatVoiceOptions
{
    public const string SectionName = "AiChatVoice";

    /// <summary>Sesle yazmada tek konuşmanın en uzun süresi (saniye); ekran bu süre dolunca kaydı kendisi bitirir.</summary>
    public int MaxSeconds { get; set; } = 90;

    /// <summary>Kaydın en büyük boyutu; konuşma kaydı (32 kbps) bunun çok altında kalır.</summary>
    public int MaxBytes { get; set; } = 4 * 1024 * 1024;

    /// <summary>Yazıya dökülen metnin en fazla uzunluğu.</summary>
    public int MaxTranscriptLength { get; set; } = 3000;

    /// <summary>Canlı sesli sohbet (OpenAI Realtime).</summary>
    public AiChatLiveVoiceOptions Live { get; set; } = new();
}

/// <summary>appsettings → "AiChatVoice:Live".</summary>
public sealed class AiChatLiveVoiceOptions
{
    public bool IsEnabled { get; set; } = true;

    /// <summary>Gerçek zamanlı ses modeli; adı OpenAI'ın canlı model listesinden (/v1/models) seçilir.</summary>
    public string Model { get; set; } = "gpt-realtime-2.1-mini";

    /// <summary>Kullanıcı seçmediyse konuşan ses.</summary>
    public string DefaultVoice { get; set; } = "marin";

    /// <summary>Seçilebilen sesler; boşsa <see cref="DefaultVoices"/>.</summary>
    public List<AiChatLiveVoiceOption> Voices { get; set; } = [];

    /// <summary>Bir görüşmenin en uzun süresi (dakika); dolunca görüşme kapatılır. OpenAI'ın sınırı 60 dakikadır.</summary>
    public int MaxMinutes { get; set; } = 30;

    /// <summary>Sözün bittiğini anlama: "semantic_vad" (cümlenin anlamına bakar) ya da "server_vad" (sessizliğe bakar).</summary>
    public string TurnDetection { get; set; } = "semantic_vad";

    /// <summary>Model fiyatı, 1 milyon token başına USD (OpenAI fiyat listesi).</summary>
    public AiChatLiveVoicePrices Prices { get; set; } = new();

    public static IReadOnlyList<AiChatLiveVoiceOption> DefaultVoices { get; } =
    [
        new() { Id = "marin", Name = "Marin (kadın)" },
        new() { Id = "cedar", Name = "Cedar (erkek)" },
        new() { Id = "coral", Name = "Coral (kadın)" },
        new() { Id = "sage", Name = "Sage (kadın)" },
        new() { Id = "ash", Name = "Ash (erkek)" },
        new() { Id = "verse", Name = "Verse (erkek)" },
    ];

    public IReadOnlyList<AiChatLiveVoiceOption> GetVoices() => Voices.Count > 0 ? Voices : DefaultVoices;
}

/// <summary>Canlı sesli sohbette seçilebilen ses.</summary>
public sealed class AiChatLiveVoiceOption
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

/// <summary>Gerçek zamanlı ses modelinin fiyatı (1 milyon token başına USD); önbellekten okunan girdi ucuzdur.</summary>
public sealed class AiChatLiveVoicePrices
{
    public decimal AudioInput { get; set; } = 10m;
    public decimal CachedAudioInput { get; set; } = 0.30m;
    public decimal AudioOutput { get; set; } = 20m;
    public decimal TextInput { get; set; } = 0.60m;
    public decimal CachedTextInput { get; set; } = 0.06m;
    public decimal TextOutput { get; set; } = 2.40m;
}
