namespace Storefront.Application.DTOs.Chat;

/// <summary>Doğrulanmış ses kaydı. Extension ve ContentType dosyanın içeriğinden bulunur, istekten alınmaz.</summary>
public sealed record StorefrontVoiceRecording(byte[] Audio, string Extension, string ContentType, int DurationSeconds);
