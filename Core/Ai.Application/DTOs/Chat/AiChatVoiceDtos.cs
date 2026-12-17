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

/// <summary>
/// Şirketin ses ayarı (AI Sohbet Ayarları → Sesli Sohbet): sesli sohbet ve sesle yazma açık mı, kullanıcı kendi sesini
/// seçmediyse konuşan ses ve bir görüşmenin en uzun süresi (dakika). Voice / MaxMinutes boşsa genel ayar geçerlidir.
/// </summary>
public sealed record AiChatVoiceSettingValues(bool IsLiveEnabled, bool IsDictationEnabled, string? Voice, int? MaxMinutes);

/// <summary>
/// Sesli Sohbet bölümü: şirketin kayıtlı değerleri, genel ayardan gelen ses ve süre üst sınırı, seçilebilen sesler. Live /
/// DictationAvailable sistemde (sunucu ayarı, yapay zekâ anahtarı) kullanılabilir olup olmadığıdır; kapalıysa şirket açsa da
/// çalışmaz. CanEdit: kullanıcı şirketin ayarını değiştirebilir (Şirket Yöneticisi, Sistem Yöneticisi).
/// </summary>
public sealed record AiChatVoiceSettingsResponse(
    AiChatVoiceSettingValues Values,
    string DefaultVoice,
    int MaxMinutesLimit,
    IReadOnlyList<AiChatLiveVoiceChoice> Voices,
    bool IsLiveAvailable,
    bool IsDictationAvailable,
    bool CanEdit);

/// <summary>Şirketin ses ayarını kaydetme. Voice / MaxMinutes boş gönderilirse genel ayar geçerli olur.</summary>
public sealed record SaveAiChatVoiceSettingsRequest(bool IsLiveEnabled, bool IsDictationEnabled, string? Voice, int? MaxMinutes);

/// <summary>Şirkette geçerli ses kuralları: genel ayar ile şirketin ayarı birleşmiş hâli (ses ve süre her zaman dolu).</summary>
public sealed record AiChatVoiceCompanyRules(bool IsLiveEnabled, bool IsDictationEnabled, string Voice, int MaxMinutes);
