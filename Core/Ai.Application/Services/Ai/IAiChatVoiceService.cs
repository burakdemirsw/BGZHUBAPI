#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services;

/// <summary>
/// AI Sohbet'te sesli sohbet: kullanıcının konuştuğu soru yazıya dökülür, soru her zamanki gibi yazıyla gönderilir. Cevabı
/// tarayıcı kendi sesiyle okur; sunucuda ses üretilmez. Yazıya dökme AI kredisinden düşer (AI Sohbet).
/// </summary>
public interface IAiChatVoiceService
{
    Task<AiChatVoiceStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Kaydı yazıya döker; konuşma anlaşılamadıysa null. Ses olmayan dosyada AI_056, uzun kayıtta AI_057, yazıya dökecek
    /// sağlayıcı yoksa AI_058, kredi bittiyse AI_CREDIT_001 fırlatır.
    /// </summary>
    Task<string?> TranscribeAsync(Guid companyId, Guid userId, AiChatVoiceClip clip, CancellationToken cancellationToken = default);
}

/// <summary>appsettings → "AiChatVoice" (verilmeyen değer varsayılanda kalır).</summary>
public sealed class AiChatVoiceOptions
{
    public const string SectionName = "AiChatVoice";

    /// <summary>Tek konuşmanın en uzun süresi (saniye); ekran bu süre dolunca kaydı kendisi bitirir.</summary>
    public int MaxSeconds { get; set; } = 90;

    /// <summary>Kaydın en büyük boyutu; konuşma kaydı (32 kbps) bunun çok altında kalır.</summary>
    public int MaxBytes { get; set; } = 4 * 1024 * 1024;

    /// <summary>Yazıya dökülen metnin en fazla uzunluğu.</summary>
    public int MaxTranscriptLength { get; set; } = 3000;
}
