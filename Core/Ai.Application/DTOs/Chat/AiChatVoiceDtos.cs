#nullable enable

namespace Ai.Application.DTOs.Chat;

/// <summary>Sesli sohbet açılabilir mi; MaxSeconds bir konuşmanın (tek sorunun) en uzun süresidir.</summary>
public sealed record AiChatVoiceStatus(bool IsAvailable, int MaxSeconds);

/// <summary>Konuşulan sorunun yazıya dökülmüş hâli; konuşma anlaşılamadıysa Text boş döner.</summary>
public sealed record AiChatVoiceTranscript(string? Text);

/// <summary>Yazıya dökülecek kayıt. DurationSeconds'ı tarayıcı ölçer; sınır ve maliyet hesabı içindir.</summary>
public sealed record AiChatVoiceClip(byte[] Audio, int DurationSeconds);
