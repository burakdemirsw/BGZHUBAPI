using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// Ses kaydını yazıya döker. Sağlayıcı OpenAI'dir; anahtar diğer AI isteklerindeki gibi sağlayıcı ayarlarından okunur ve her
/// istek AI istek loglarına maliyetiyle yazılır.
/// </summary>
public interface ISpeechToTextService
{
    /// <summary>Yazıya dökme kullanılabilir mi (aktif OpenAI sağlayıcısı ve anahtarı var mı).</summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

    /// <summary>Kaydın yazıya dökülmüş hâli; sağlayıcı hata verirse ya da kayıtta konuşma yoksa null (hata fırlatmaz).</summary>
    Task<string?> TranscribeAsync(SpeechToTextRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Yazıya dökülecek kayıt. FileName'in uzantısı sağlayıcıya biçimi söyler (webm, m4a, ogg…); DurationSeconds yalnız maliyet
/// hesabı içindir ve tarayıcıdan gelir: ücret kaydın boyutundan çıkan süreden az hesaplanmaz. LogContext isteği başlatan
/// uygulamayı ve kaydı taşır.
/// </summary>
public sealed record SpeechToTextRequest(
    byte[] Audio,
    string FileName,
    string ContentType,
    int DurationSeconds,
    AiRequestLogContext LogContext);

/// <summary>appsettings → "SpeechToText" (verilmeyen değer varsayılanda kalır).</summary>
public sealed class SpeechToTextOptions
{
    public const string SectionName = "SpeechToText";

    public string Model { get; set; } = "gpt-4o-mini-transcribe";
    /// <summary>Konuşmanın dili (ISO 639-1); verilince kısa kayıtlar daha doğru yazılır.</summary>
    public string Language { get; set; } = "tr";
    /// <summary>Dakikanın USD fiyatı; model sohbet modelleri listesinde olmadığı için maliyet buradan hesaplanır.</summary>
    public decimal UsdPerMinute { get; set; } = 0.003m;
    public int TimeoutSeconds { get; set; } = 30;
}
