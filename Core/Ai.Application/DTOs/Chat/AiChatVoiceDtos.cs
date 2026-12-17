#nullable enable

using System.Collections.Generic;

namespace Ai.Application.DTOs.Chat;

/// <summary>
/// Ses kullanılabilir mi. IsAvailable: konuşmayı yazıya dökecek yapay zekâ tanımlı (sesle yazma); MaxSeconds sesle yazmada
/// tek konuşmanın en uzun süresidir. Live: canlı sesli sohbet açılabiliyorsa ayarları, açılamıyorsa null.
/// </summary>
public sealed record AiChatVoiceStatus(bool IsAvailable, int MaxSeconds, AiChatLiveVoiceStatus? Live);

/// <summary>Canlı sesli sohbetin ayarları: bir görüşmenin en uzun süresi (dakika), varsayılan ses ve seçilebilen sesler.</summary>
public sealed record AiChatLiveVoiceStatus(int MaxMinutes, string DefaultVoice, IReadOnlyList<AiChatLiveVoiceChoice> Voices);

/// <summary>Seçilebilen ses: kimliği ve ekranda görünen adı.</summary>
public sealed record AiChatLiveVoiceChoice(string Id, string Name);

/// <summary>Konuşulan sorunun yazıya dökülmüş hâli; konuşma anlaşılamadıysa Text boş döner.</summary>
public sealed record AiChatVoiceTranscript(string? Text);

/// <summary>Yazıya dökülecek kayıt. DurationSeconds'ı tarayıcı ölçer; sınır ve maliyet hesabı içindir.</summary>
public sealed record AiChatVoiceClip(byte[] Audio, int DurationSeconds);

/// <summary>Canlı sesli sohbeti başlatma: tarayıcının WebRTC bağlantı teklifi (SDP) ve seçtiği ses (boşsa varsayılan).</summary>
public sealed record StartAiChatLiveVoiceRequest(string? Sdp, string? Voice);

/// <summary>
/// Başlayan görüşme: kimliği (kapatmak için), OpenAI'ın bağlantı cevabı (SDP) ve en uzun süresi (dakika). IsTranscribed:
/// kullanıcının sözü yazıya dökülüyor; ekran AI Sohbet'e ses modelinin yazdığı soruyu değil bu yazıyı gönderir.
/// </summary>
public sealed record AiChatLiveVoiceCall(string CallId, string Sdp, int MaxMinutes, bool IsTranscribed);
